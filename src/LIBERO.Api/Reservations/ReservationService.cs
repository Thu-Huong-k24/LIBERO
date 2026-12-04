using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;

namespace LIBERO.Api.Reservations;

/// <summary>
/// Logic đặt giữ (FR-RES-01…05, BR-04, BR-09, BR-14, BR-15, BR-38, BR-39) trên <see cref="IReservationRepository"/>.
/// Mọi thao tác ghi chạy trong một transaction, khóa bản sao tăng dần rồi mới khóa đầu sách. Kết quả là
/// <see cref="Result{T}"/>; tầng endpoint đổi <see cref="RuleViolation"/> sang <c>ApiException</c>.
/// Chưa gồm gửi email/thông báo (BE-008, BE-009).
/// </summary>
public sealed class ReservationService(
    IReservationRepository repository,
    IBusinessParametersProvider parametersProvider,
    TimeProvider clock)
{
    /// <summary>Tình trạng của bản sao có thể giữ/cho mượn (D-05): Good hoặc MinorDamage.</summary>
    private static bool IsUsable(CopyRecord c) => c.Condition is CopyCondition.Good or CopyCondition.MinorDamage;

    // ===== Đặt giữ (POST /api/reservations) =====

    public Task<Result<ReservationRecord>> CreateAsync(int readerId, int bookId, CancellationToken ct = default)
        => repository.InTransactionAsync<ReservationRecord>(async () =>
        {
            var parameters = await parametersProvider.GetAsync(ct);
            var now = clock.GetUtcNow();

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
            var copy = copies.Where(c => c.Status == CopyStatus.Available && IsUsable(c)).MinBy(c => c.BookCopyId);
            if (copy is null) return Violations.ConcurrencyConflict();

            var lockedBook = await repository.LockBookAsync(bookId, ct);
            if (lockedBook is null) return Violations.BookNotFound();

            var transition = CopyStateMachine.Apply(copy.Status, CopyEvent.Reserve);
            if (!transition.IsSuccess) return transition.Violation!;

            copy.Status = transition.Value.To;
            ApplyStock(lockedBook, transition.Value.AvailableDelta);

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
            await repository.SaveChangesAsync(ct);
            return reservation;
        }, ct);

    // ===== Độc giả hủy (DELETE /api/reservations/{id}/cancel) =====

    public Task<Result<ReservationRecord>> CancelAsync(int readerId, int reservationId, CancellationToken ct = default)
        => TransitionAsync(reservationId, ReservationEvent.Cancel, ownerId: readerId, ct);

    // ===== Thủ thư xác nhận / từ chối (PUT …/confirm, …/reject) =====

    public Task<Result<ReservationRecord>> ConfirmAsync(int reservationId, CancellationToken ct = default)
        => TransitionAsync(reservationId, ReservationEvent.Confirm, ownerId: null, ct);

    public Task<Result<ReservationRecord>> RejectAsync(int reservationId, CancellationToken ct = default)
        => TransitionAsync(reservationId, ReservationEvent.Reject, ownerId: null, ct);

    // ===== Hết hạn giữ (job, BR-04): trả số đơn đã hết hạn =====

    public Task<Result<int>> ExpireDueAsync(CancellationToken ct = default)
        => repository.InTransactionAsync<int>(async () =>
        {
            var now = clock.GetUtcNow();
            var due = await repository.FindOpenExpiredAsync(now, ct);
            var expired = 0;

            // Khóa theo BookCopyId tăng dần để hai job/giao dịch không khóa chéo nhau (BR-38).
            foreach (var reservation in due.OrderBy(r => r.BookCopyId))
            {
                var result = await ApplyAsync(reservation, ReservationEvent.Expire, now, ct);
                if (!result.IsSuccess) return result.Violation!;
                expired++;
            }

            await repository.SaveChangesAsync(ct);
            return expired;
        }, ct);

    private Task<Result<ReservationRecord>> TransitionAsync(
        int reservationId, ReservationEvent ev, int? ownerId, CancellationToken ct)
        => repository.InTransactionAsync<ReservationRecord>(async () =>
        {
            var now = clock.GetUtcNow();
            var reservation = await repository.FindReservationAsync(reservationId, ct);
            if (reservation is null) return Violations.ReservationNotFound();

            // BR-32: chỉ chủ đơn mới hủy được đơn của mình.
            if (ownerId is { } owner && reservation.ReaderId != owner) return Violations.NotReservationOwner();

            // Đơn quá hạn mà job chưa chạy vẫn không thao tác được ("trước thời điểm hết hạn", BR-04).
            // Dùng "sau" thay vì "từ": đúng thời điểm ExpiresAt vẫn còn trong "tối đa 72 giờ".
            if (ReservationStateMachine.IsOpen(reservation.Status) && now > reservation.ExpiresAt)
                return Violations.ReservationExpired();

            var result = await ApplyAsync(reservation, ev, now, ct);
            if (!result.IsSuccess) return result.Violation!;

            await repository.SaveChangesAsync(ct);
            return reservation;
        }, ct);

    /// <summary>Đổi trạng thái đơn; nếu đơn rời trạng thái mở mà không mượn thì nhả bản sao và +1 tồn (BR-09).</summary>
    private async Task<Result> ApplyAsync(ReservationRecord reservation, ReservationEvent ev, DateTimeOffset now, CancellationToken ct)
    {
        var next = ReservationStateMachine.Apply(reservation.Status, ev);
        if (!next.IsSuccess) return next.Violation!;

        if (ReservationStateMachine.ReleasesCopy(ev))
        {
            var copy = await repository.LockCopyAsync(reservation.BookCopyId, ct);
            if (copy is null) return Violations.ConcurrencyConflict();

            var transition = CopyStateMachine.Apply(copy.Status, CopyEvent.ReleaseReservation);
            if (!transition.IsSuccess) return transition.Violation!;

            var book = await repository.LockBookAsync(reservation.BookId, ct); // sau khi đã khóa bản sao (BR-38)
            if (book is null) return Violations.BookNotFound();

            copy.Status = transition.Value.To;
            ApplyStock(book, transition.Value.AvailableDelta);
        }

        reservation.Status = next.Value;
        reservation.ProcessedAt = now;
        return Result.Ok();
    }

    /// <summary>BR-09, BR-40: 0 ≤ AvailableCopies ≤ TotalCopies. Vi phạm nghĩa là dữ liệu đã hỏng → lỗi hệ thống, không phải lỗi người dùng.</summary>
    private static void ApplyStock(BookRecord book, int delta)
    {
        var next = book.AvailableCopies + delta;
        if (next < 0 || next > book.TotalCopies)
            throw new InvalidOperationException(
                $"Vi phạm BR-40: AvailableCopies={next} ngoài khoảng 0..{book.TotalCopies} (BookId={book.BookId}).");
        book.AvailableCopies = next;
    }
}
