using System.Globalization;
using System.Net.Mail;
using LIBERO.Api.Auditing;
using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.Extensions.Logging;

namespace LIBERO.Api.Reservations;

/// <summary>
/// Logic đặt giữ (FR-RES-01…05, BR-04, BR-09, BR-14, BR-15, BR-38, BR-39) trên <see cref="IReservationRepository"/>.
/// Mọi thao tác ghi chạy trong một transaction, khóa bản sao tăng dần rồi mới khóa đầu sách. Kết quả là
/// <see cref="Result{T}"/>; tầng endpoint đổi <see cref="RuleViolation"/> sang <c>ApiException</c>.
/// </summary>
public sealed class ReservationService(
    IReservationRepository repository,
    IBusinessParametersProvider parametersProvider,
    TimeProvider clock,
    ILogger<ReservationService>? logger = null,
    IEmailSender? emailSender = null,
    INotificationService? notifications = null,
    IAuditLogWriter? auditLog = null)
{
    /// <summary>Tình trạng của bản sao có thể giữ/cho mượn (D-05): Good hoặc MinorDamage.</summary>
    private static bool IsUsable(CopyRecord c) => c.Condition is CopyCondition.Good or CopyCondition.MinorDamage;

    // ===== Đặt giữ (POST /api/reservations) =====

    public async Task<Result<ReservationRecord>> CreateAsync(int readerId, int bookId, CancellationToken ct = default)
    {
        // Đơn quá hạn mà job chưa chạy vẫn giữ bản sao và chặn đặt lại (DUPLICATE_RESERVATION / hết sách giả): hết hạn trước khi kiểm tra.
        await ExpireOverdueBeforeReadAsync(ct);
        return await CreateCoreAsync(readerId, bookId, ct);
    }

    private Task<Result<ReservationRecord>> CreateCoreAsync(int readerId, int bookId, CancellationToken ct)
        => repository.InTransactionAsync<ReservationRecord>(async () =>
        {
            var parameters = await parametersProvider.GetAsync(ct);

            var reader = await repository.FindReaderAsync(readerId, ct);
            if (reader is null) return Violations.ReaderNotFound();

            // BR-15, theo thứ tự: tài khoản Active → không nợ phạt → còn bản khả dụng. 403 cho tài khoản khóa (#21, D-27).
            if (reader.Status == UserStatus.Locked) return Violations.AccountLocked(ViolationKind.Forbidden);
            if (reader.UnpaidFineAmount > 0) return Violations.UnpaidFines(reader.UnpaidFineAmount, forCounterStaff: false);

            var book = await repository.FindBookAsync(bookId, ct);
            if (book is null || !book.IsActive) return Violations.BookNotFound(); // BR-21: sách vô hiệu hóa không nhận giao dịch mới

            // Đơn trùng được báo trước "hết sách": nếu độc giả đang giữ bản cuối thì lý do đúng là đã đặt rồi.
            if (await repository.HasOpenReservationAsync(readerId, bookId, ct)) return Violations.DuplicateReservation();

            // Đọc tồn trước khi khóa. Hết sách ngay từ đầu → BOOK_UNAVAILABLE; còn khi đọc nhưng hết sau khi khóa
            // (người khác giữ bản cuối trong lúc đó) → CONCURRENCY_CONFLICT với thông báo của BR-39.
            if (book.AvailableCopies < 1) return Violations.BookUnavailable();

            // BR-38: khóa bản sao theo BookCopyId tăng dần, sau đó mới khóa đầu sách.
            var copies = await repository.LockCopiesOfBookAsync(bookId, ct);
            // Kiểm tra lại sau khi có khóa: hai request đồng thời của cùng độc giả trên sách 1 bản sẽ trả DUPLICATE_RESERVATION thay vì CONCURRENCY_CONFLICT.
            if (await repository.HasOpenReservationAsync(readerId, bookId, ct)) return Violations.DuplicateReservation();

            var copy = copies.Where(c => c.Status == CopyStatus.Available && IsUsable(c)).MinBy(c => c.BookCopyId);
            if (copy is null) return Violations.ConcurrencyConflict();

            var lockedBook = await repository.LockBookAsync(bookId, ct);
            if (lockedBook is null) return Violations.BookNotFound();

            // Đọc đồng hồ sau khi đã có đủ khóa: chờ khóa có thể lâu, ReservedAt và hạn giữ phải tính từ lúc thật sự giữ được bản sao.
            var now = clock.GetUtcNow();

            var transition = CopyStateMachine.Apply(copy.Status, CopyEvent.Reserve);
            if (!transition.IsSuccess) return transition.Violation!;

            copy.Status = transition.Value.To;
            BookStock.Apply(lockedBook, transition.Value.AvailableDelta);

            var number = await repository.NextReservationNumberAsync(ct);
            var reservation = new ReservationRecord
            {
                Code = $"RS-{number:D4}",
                ReaderId = readerId,
                BookId = bookId,
                BookCopyId = copy.BookCopyId,
                Status = ReservationStatus.Pending,
                ReservedAt = now,
                ExpiresAt = now.AddHours(parameters.ReserveHours) // BR-04, chốt theo tham số lúc đặt (BR-35)
            };
            await repository.AddReservationAsync(reservation, ct);

            if (notifications is not null)
                await notifications.AddForRoleAsync(UserRole.Librarian, BuildCreatedNotification(reader, book, reservation), ct);

            await repository.SaveChangesAsync(ct);

            if (emailSender is not null)
                await TryQueueConfirmationEmailAsync(reader, book, copy, reservation, ct);

            return reservation;
        }, ct);

    private async Task TryQueueConfirmationEmailAsync(
        ReaderRecord reader, BookRecord book, CopyRecord copy, ReservationRecord reservation, CancellationToken ct)
        => await TryQueueEmailAsync(reader, r => BuildConfirmationEmail(r, book, copy, reservation), reservation.Code, "xác nhận", ct);

    private async Task TryQueueExpiredEmailAsync(ReservationRecord reservation, BookRecord? book, CancellationToken ct)
    {
        var reader = await repository.FindReaderAsync(reservation.ReaderId, ct);
        await TryQueueEmailAsync(reader, r => BuildExpiredEmail(r, reservation, book), reservation.Code, "hết hạn", ct);
    }

    private async Task TryQueueEmailAsync(
        ReaderRecord? reader, Func<ReaderRecord, EmailMessage> buildEmail, string reservationCode, string actionLabel, CancellationToken ct)
    {
        if (reader is null || !IsValidEmailAddress(reader.Email))
        {
            if (!string.IsNullOrWhiteSpace(reader?.Email))
                logger?.LogWarning("Email độc giả {ReaderId} không hợp lệ nên bỏ qua gửi {Action} đơn {ReservationCode}.", reader.UserId, actionLabel, reservationCode);
            return;
        }

        try
        {
            await emailSender!.QueueAsync(buildEmail(reader), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // D-29, UC-06 [E5]: lỗi xếp hàng email không được làm hỏng giao dịch đặt giữ.
            logger?.LogWarning(ex, "Không xếp được email {Action} cho đơn {ReservationCode}.", actionLabel, reservationCode);
        }
    }

    private static bool IsValidEmailAddress(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var trimmed = email.Trim();
        return trimmed.Length <= 255
            && MailAddress.TryCreate(trimmed, out var parsed)
            && parsed.Address == trimmed;
    }

    private static NotificationContent BuildCreatedNotification(ReaderRecord reader, BookRecord book, ReservationRecord reservation)
    {
        var readerLabel = string.IsNullOrWhiteSpace(reader.UserCode) ? reader.FullName : $"{reader.FullName} ({reader.UserCode})";
        var bookTitle = string.IsNullOrWhiteSpace(book.Title) ? $"#{book.BookId}" : book.Title;
        var message = $"Độc giả {readerLabel} vừa đặt giữ sách \"{bookTitle}\" (mã đơn {reservation.Code}).";
        if (message.Length > NotificationContent.MaxMessage)
            message = message[..(NotificationContent.MaxMessage - 3)] + "...";

        return new NotificationContent(
            NotificationType.Info,
            "Yêu cầu đặt giữ sách mới",
            message,
            NotificationTargets.Desk,
            NotificationTargets.DeskReservations,
            reservation.Code);
    }

    private static EmailMessage BuildConfirmationEmail(
        ReaderRecord reader, BookRecord book, CopyRecord copy, ReservationRecord reservation)
    {
        var expiresLocal = reservation.ExpiresAt.ToOffset(VietnamCalendar.Offset);
        var expiresText = expiresLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var bookTitle = string.IsNullOrWhiteSpace(book.Title) ? $"#{book.BookId}" : book.Title;
        var subject = $"Xác nhận đặt giữ sách {reservation.Code}";
        var body =
            $"Xin chào {reader.FullName},\n\n" +
            $"Yêu cầu đặt giữ sách của bạn đã được ghi nhận với mã đơn {reservation.Code}.\n" +
            $"- Sách: {bookTitle}\n" +
            $"- Mã bản sao: {copy.Barcode}\n" +
            $"- Hạn nhận sách tại quầy: {expiresText} (giờ Việt Nam)\n\n" +
            "Vui lòng đến quầy thư viện nhận sách trước thời hạn trên.";

        return new EmailMessage(
            reader.Email.Trim(),
            subject,
            body,
            reader.UserId,
            $"reservation-created:{reservation.Code}");
    }

    private static EmailMessage BuildExpiredEmail(ReaderRecord reader, ReservationRecord reservation, BookRecord? book)
    {
        var bookTitle = string.IsNullOrWhiteSpace(book?.Title) ? $"#{reservation.BookId}" : book.Title;
        var subject = $"Đơn đặt giữ {reservation.Code} đã hết hạn";
        var body =
            $"Xin chào {reader.FullName},\n\n" +
            $"Đơn đặt giữ {reservation.Code} cho sách \"{bookTitle}\" đã hết thời hạn giữ tại quầy nên hệ thống đã tự động hủy và hoàn trả bản sao về kho.\n" +
            "Nếu vẫn có nhu cầu, bạn có thể đặt giữ lại trên ứng dụng LIBERO.";

        return new EmailMessage(
            reader.Email.Trim(),
            subject,
            body,
            reader.UserId,
            $"reservation-expired:{reservation.Code}");
    }

    private static NotificationContent BuildExpiredNotification(ReservationRecord reservation, BookRecord? book)
    {
        var bookTitle = string.IsNullOrWhiteSpace(book?.Title) ? $"#{reservation.BookId}" : book.Title;
        var message = $"Đơn đặt giữ {reservation.Code} cho sách \"{bookTitle}\" đã quá hạn giữ nên hệ thống đã tự động hủy.";
        if (message.Length > NotificationContent.MaxMessage)
            message = message[..(NotificationContent.MaxMessage - 3)] + "...";

        return new NotificationContent(
            NotificationType.Warning,
            "Đơn đặt giữ đã hết hạn",
            message,
            NotificationTargets.Reservations,
            TargetRefId: reservation.Code);
    }

    // ===== Độc giả hủy (DELETE /api/reservations/{id}/cancel) =====

    public Task<Result<ReservationRecord>> CancelAsync(int readerId, int reservationId, CancellationToken ct = default)
        => TransitionAsync(reservationId, ReservationEvent.Cancel, ownerId: readerId, actorUserId: null, ct);

    // ===== Thủ thư xác nhận / từ chối (PUT …/confirm, …/reject) =====

    public Task<Result<ReservationRecord>> ConfirmAsync(int reservationId, int actorUserId, CancellationToken ct = default)
        => TransitionAsync(reservationId, ReservationEvent.Confirm, ownerId: null, actorUserId, ct);

    public Task<Result<ReservationRecord>> RejectAsync(int reservationId, int actorUserId, CancellationToken ct = default)
        => TransitionAsync(reservationId, ReservationEvent.Reject, ownerId: null, actorUserId, ct);

    // ===== Hết hạn giữ (job, BR-04): trả tổng số đơn đã hết hạn =====

    /// <summary>Số đơn xử lý tối đa trong một transaction của job hết hạn (giữ ít khóa, tránh giao dịch quá dài).</summary>
    public const int ExpireBatchSize = 100;

    /// <summary>
    /// Xử lý theo lô, mỗi lô một transaction. Đơn đã bị giao dịch khác đổi trạng thái trong lúc chờ khóa thì bỏ qua;
    /// đơn có dữ liệu bất thường (bản sao không ở trạng thái Reserved…) bị ghi log và bỏ qua để không chặn các đơn khác.
    /// </summary>
    public async Task<Result<int>> ExpireDueAsync(CancellationToken ct = default)
    {
        var total = 0;
        var cursor = 0; // phân trang theo khóa: lô sau chỉ lấy đơn có ReservationId lớn hơn đơn cuối của lô trước
        while (true)
        {
            var after = cursor;
            var batch = await repository.InTransactionAsync<BatchOutcome>(() => ExpireBatchAsync(after, ct), ct);
            if (!batch.IsSuccess) return batch.Violation!;

            total += batch.Value.Expired;
            // Hết đơn thì dừng. Đơn lỗi bị bỏ qua nhưng con trỏ vẫn tiến, nên lô toàn đơn lỗi không chặn các đơn hợp lệ
            // đứng sau và vòng lặp luôn kết thúc.
            if (batch.Value.Found < ExpireBatchSize) return total;
            cursor = batch.Value.LastReservationId;
        }
    }

    /// <summary>
    /// Hết hạn theo yêu cầu (BR-04): gọi trước khi liệt kê đơn hoặc đặt giữ để người dùng không thấy đơn quá hạn là "Pending"
    /// trong lúc job nền chưa chạy. Dùng cùng đường xử lý (khóa, lô) với job nên idempotent và an toàn khi chạy đồng thời.
    /// Lỗi của lượt dọn chỉ được ghi log, không làm hỏng yêu cầu đang xử lý.
    /// </summary>
    public async Task ExpireOverdueBeforeReadAsync(CancellationToken ct = default)
    {
        // Truy vấn nhẹ ngoài transaction: không có đơn quá hạn (trường hợp thường gặp) thì không mở transaction nào.
        var anyDue = await repository.FindOpenExpiredAsync(clock.GetUtcNow(), 0, 1, ct);
        if (anyDue.Count == 0) return;

        var result = await ExpireDueAsync(ct);
        if (!result.IsSuccess)
            logger?.LogWarning("Không dọn được đơn quá hạn trước khi đọc: {Code} {Message}", result.Violation!.Code, result.Violation.Message);
    }

    private readonly record struct BatchOutcome(int Found, int Expired, int LastReservationId);

    private async Task<Result<BatchOutcome>> ExpireBatchAsync(int afterReservationId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var due = (await repository.FindOpenExpiredAsync(now, afterReservationId, ExpireBatchSize, ct))
            .OrderBy(r => r.BookCopyId).ToList();
        var lastId = due.Count == 0 ? afterReservationId : due.Max(r => r.ReservationId);

        // BR-38, thứ tự khóa chung: mọi bản sao (BookCopyId tăng dần) → các đơn → mọi đầu sách (BookId tăng dần).
        var copies = new Dictionary<int, CopyRecord?>();
        foreach (var copyId in due.Select(r => r.BookCopyId).Distinct().Order())
            copies[copyId] = await repository.LockCopyAsync(copyId, ct);

        // Đọc lại sau khi khóa: đơn có thể đã bị hủy/hết hạn, bản sao đã được người khác giữ lại.
        var locked = new List<ReservationRecord>();
        foreach (var peek in due)
        {
            var reservation = await repository.LockReservationAsync(peek.ReservationId, ct);
            if (reservation is null || !ReservationStateMachine.IsOpen(reservation.Status) || now <= reservation.ExpiresAt)
                continue;
            locked.Add(reservation);
        }

        var books = new Dictionary<int, BookRecord?>();
        foreach (var bookId in locked.Select(r => r.BookId).Distinct().Order())
            books[bookId] = await repository.LockBookAsync(bookId, ct);

        var expired = 0;
        var expiredItems = new List<(ReservationRecord Reservation, BookRecord? Book)>();
        foreach (var reservation in locked)
        {
            var book = books[reservation.BookId];
            var result = Release(reservation, ReservationEvent.Expire, copies[reservation.BookCopyId], book, now);
            if (!result.IsSuccess)
            {
                logger?.LogWarning(
                    "Bỏ qua đơn {ReservationId} khi xử lý hết hạn: {Code} {Message}",
                    reservation.ReservationId, result.Violation!.Code, result.Violation.Message);
                continue;
            }

            notifications?.Add(reservation.ReaderId, BuildExpiredNotification(reservation, book));
            expiredItems.Add((reservation, book));
            expired++;
        }

        await repository.SaveChangesAsync(ct);

        if (emailSender is not null)
        {
            foreach (var (reservation, book) in expiredItems)
                await TryQueueExpiredEmailAsync(reservation, book, ct);
        }

        return new BatchOutcome(due.Count, expired, lastId);
    }

    private Task<Result<ReservationRecord>> TransitionAsync(
        int reservationId, ReservationEvent ev, int? ownerId, int? actorUserId, CancellationToken ct)
        => repository.InTransactionAsync<ReservationRecord>(async () =>
        {
            // Đọc không khóa chỉ để biết chủ đơn và bản sao cần khóa (cả hai không đổi suốt đời đơn).
            var peek = await repository.FindReservationAsync(reservationId, ct);
            if (peek is null) return Violations.ReservationNotFound();

            // BR-32: chỉ chủ đơn mới hủy được đơn của mình.
            if (ownerId is { } owner && peek.ReaderId != owner) return Violations.NotReservationOwner();

            // BR-38: bản sao → đơn → đầu sách.
            CopyRecord? copy = null;
            if (ReservationStateMachine.ReleasesCopy(ev))
                copy = await repository.LockCopyAsync(peek.BookCopyId, ct);

            // Trạng thái chỉ đáng tin sau khi đã khóa: đơn có thể vừa bị giao dịch khác hủy/hết hạn.
            var reservation = await repository.LockReservationAsync(reservationId, ct);
            if (reservation is null) return Violations.ReservationNotFound();

            // Đọc đồng hồ sau khi đã khóa bản sao và đơn: thời gian chờ khóa không được làm lệch phép kiểm hạn giữ.
            var now = clock.GetUtcNow();

            // Đơn quá hạn mà job chưa chạy vẫn không thao tác được ("trước thời điểm hết hạn", BR-04).
            // Dùng "sau" thay vì "từ": đúng thời điểm ExpiresAt vẫn còn trong "tối đa 72 giờ".
            if (ReservationStateMachine.IsOpen(reservation.Status) && now > reservation.ExpiresAt)
                return Violations.ReservationExpired();

            BookRecord? book = null;
            if (copy is not null && ReservationStateMachine.IsOpen(reservation.Status))
                book = await repository.LockBookAsync(reservation.BookId, ct);

            var previousStatus = reservation.Status;
            var result = Release(reservation, ev, copy, book, now);
            if (!result.IsSuccess) return result.Violation!;

            if (ev == ReservationEvent.Confirm)
            {
                reservation.ConfirmedBy = actorUserId;
                notifications?.Add(reservation.ReaderId, new NotificationContent(
                    NotificationType.Success,
                    "Đơn đặt giữ đã được xác nhận",
                    $"Đơn đặt giữ {reservation.Code} đã được thủ thư xác nhận. Vui lòng đến quầy nhận sách trước hạn.",
                    NotificationTargets.Reservations,
                    TargetRefId: reservation.Code));

                auditLog?.Add(new AuditEntry(
                    AuditActions.ReservationConfirmed,
                    EntityType: "Reservation",
                    EntityId: reservation.Code,
                    Details: new
                    {
                        before = new { status = previousStatus.ToString() },
                        after = new
                        {
                            status = reservation.Status.ToString(),
                            confirmedBy = reservation.ConfirmedBy,
                            confirmedAt = reservation.ProcessedAt
                        }
                    },
                    ActorUserId: actorUserId));
            }
            else if (ev == ReservationEvent.Reject)
            {
                notifications?.Add(reservation.ReaderId, new NotificationContent(
                    NotificationType.Warning,
                    "Đơn đặt giữ bị từ chối",
                    $"Đơn đặt giữ {reservation.Code} đã bị thủ thư từ chối. Bạn có thể chọn cuốn sách khác.",
                    NotificationTargets.Reservations,
                    TargetRefId: reservation.Code));

                auditLog?.Add(new AuditEntry(
                    AuditActions.ReservationRejected,
                    EntityType: "Reservation",
                    EntityId: reservation.Code,
                    Details: new
                    {
                        before = new { status = previousStatus.ToString() },
                        after = new
                        {
                            status = reservation.Status.ToString(),
                            closedAt = reservation.ProcessedAt
                        }
                    },
                    ActorUserId: actorUserId));
            }

            await repository.SaveChangesAsync(ct);
            return reservation;
        }, ct);

    /// <summary>
    /// Đổi trạng thái đơn (các tài nguyên đã được khóa sẵn); nếu đơn rời trạng thái mở mà không mượn thì nhả bản sao và
    /// +1 tồn (BR-09). Mọi kiểm tra chạy trước khi sửa bất kỳ bản ghi nào, nên thất bại không để lại thay đổi nửa chừng.
    /// </summary>
    private static Result Release(
        ReservationRecord reservation, ReservationEvent ev, CopyRecord? copy, BookRecord? book, DateTimeOffset now)
    {
        var next = ReservationStateMachine.Apply(reservation.Status, ev);
        if (!next.IsSuccess) return next.Violation!;

        if (ReservationStateMachine.ReleasesCopy(ev))
        {
            if (copy is null) return Violations.ConcurrencyConflict();

            var transition = CopyStateMachine.Apply(copy.Status, CopyEvent.ReleaseReservation);
            if (!transition.IsSuccess) return transition.Violation!;

            if (book is null) return Violations.BookNotFound();

            BookStock.Apply(book, transition.Value.AvailableDelta);
            copy.Status = transition.Value.To;
        }

        reservation.Status = next.Value;
        reservation.ProcessedAt = now;
        return Result.Ok();
    }
}
