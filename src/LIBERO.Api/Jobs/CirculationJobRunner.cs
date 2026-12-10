using System.Globalization;
using System.Net.Mail;
using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Api.Reservations;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LIBERO.Api.Jobs;

/// <summary>
/// Thực thi từng lượt các tác vụ nền lưu thông theo lịch UC-20 / SRS §9.6 (BE-309):
/// hết hạn đặt giữ, đánh dấu quá hạn, nhắc trả sách trước 2 ngày và nhắc đơn giữ sắp hết hạn trong 12 giờ.
/// Mọi thao tác ghi chạy trong transaction có khóa hàng đúng thứ tự BR-38 và dùng <see cref="IEmailSender"/> với DedupeKey (D-29).
/// </summary>
public sealed class CirculationJobRunner(
    LiberoDbContext db,
    ReservationService reservations,
    IBusinessParametersProvider parametersProvider,
    INotificationService notifications,
    IEmailSender emailSender,
    TimeProvider clock,
    ILogger<CirculationJobRunner> logger)
{
    private const int BatchSize = 100;
    private const string OverdueTitle = "Sách mượn đã quá hạn";
    private const string DueReminderTitle = "Sách sắp đến hạn trả";
    private const string ReservationExpiringTitle = "Đơn đặt giữ sắp hết hạn";

    /// <summary>FR-RES-06, BR-04, BR-09, BR-11: hủy đơn đặt giữ quá hạn, hoàn tồn, thông báo và email.</summary>
    public async Task<int> ExpireReservationsAsync(CancellationToken ct = default)
    {
        var result = await reservations.ExpireDueAsync(ct);
        if (!result.IsSuccess)
        {
            logger.LogWarning("Job hết hạn đặt giữ thất bại: {Code} {Message}", result.Violation!.Code, result.Violation.Message);
            return 0;
        }

        return result.Value;
    }

    /// <summary>
    /// FR-JOB-01, BR-17, BR-25: đánh dấu phiếu Borrowed quá ngày lịch Việt Nam sang Overdue theo từng lô có khóa (BR-38),
    /// tạo thông báo + email cho độc giả và thông báo tổng hợp cho thủ thư.
    /// </summary>
    public async Task<int> MarkOverdueLoansAsync(CancellationToken ct = default)
    {
        var todayVn = VietnamCalendar.ToLocalDate(clock.GetUtcNow());
        var startOfTodayUtc = StartOfVietnamDayUtc(todayVn);
        var totalMarked = 0;
        long cursor = 0;

        while (true)
        {
            var candidates = await db.Loans
                .AsNoTracking()
                .Where(l => l.LoanId > cursor && l.Status == LoanStatus.Borrowed && l.DueDate < startOfTodayUtc)
                .OrderBy(l => l.LoanId)
                .Select(l => new { l.LoanId, l.BookCopyId })
                .Take(BatchSize)
                .ToListAsync(ct);

            if (candidates.Count == 0)
                break;

            var lastId = candidates[^1].LoanId;
            try
            {
                totalMarked += await MarkOverdueBatchAsync(
                    candidates.Select(c => c.LoanId).ToList(),
                    candidates.Select(c => c.BookCopyId).ToList(),
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // UC-20 [E2]: lỗi lô này không chặn các lô kế tiếp.
                logger.LogWarning(ex, "Lỗi khi đánh dấu quá hạn lô phiếu sau LoanId={Cursor}.", cursor);
            }

            if (candidates.Count < BatchSize)
                break;

            cursor = lastId;
        }

        if (totalMarked > 0)
        {
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await notifications.AddForRoleAsync(
                    UserRole.Librarian,
                    new NotificationContent(
                        NotificationType.Warning,
                        "Có phiếu mượn quá hạn mới",
                        $"Hệ thống vừa đánh dấu {totalMarked} phiếu mượn quá hạn cần theo dõi.",
                        NotificationTargets.Desk,
                        NotificationTargets.DeskReturn,
                        $"overdue:{todayVn:yyyy-MM-dd}"),
                    ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Không tạo được thông báo tổng hợp quá hạn cho thủ thư.");
            }
        }

        return totalMarked;
    }

    private async Task<int> MarkOverdueBatchAsync(
        IReadOnlyCollection<long> loanIds,
        IReadOnlyCollection<long> copyIds,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // BR-38: khóa bản sao theo BookCopyId tăng dần trước rồi mới khóa phiếu theo LoanId tăng dần.
        await db.LockBookCopiesAsync(copyIds, ct);

        var lockedLoans = new List<Data.Entities.Loan>(loanIds.Count);
        foreach (var loanId in loanIds)
        {
            var loan = await db.LockLoanAsync(loanId, ct);
            if (loan is not null)
                lockedLoans.Add(loan);
        }

        var now = clock.GetUtcNow();
        var parameters = await parametersProvider.GetAsync(ct);
        var overdueLoans = lockedLoans
            .Where(l => l.Status == LoanStatus.Borrowed && LoanRules.IsOverdue(l.DueDate, now))
            .ToList();

        if (overdueLoans.Count == 0)
            return 0;

        var infoByLoanId = await db.Loans
            .AsNoTracking()
            .Where(l => overdueLoans.Select(x => x.LoanId).Contains(l.LoanId))
            .Select(l => new
            {
                l.LoanId,
                l.User!.FullName,
                l.User.Email,
                BookTitle = l.BookCopy!.Book!.Title
            })
            .ToDictionaryAsync(x => x.LoanId, ct);

        var queued = new List<(Data.Entities.Loan Loan, string FullName, string Email, string BookTitle, int Days, decimal Fine)>(overdueLoans.Count);
        foreach (var loan in overdueLoans)
        {
            loan.Status = LoanStatus.Overdue;

            var days = LoanRules.OverdueDays(loan.DueDate, now);
            var fine = LoanRules.ProvisionalFine(loan.DueDate, now, parameters.FineRate);
            var info = infoByLoanId[loan.LoanId];

            var message = TruncateMessage(
                $"Sách \"{info.BookTitle}\" (phiếu {loan.LoanCode}) đã quá hạn {days} ngày. Phạt tạm tính: {FormatMoney(fine)}. Vui lòng trả sách tại quầy thủ thư.");
            notifications.Add(
                checked((int)loan.UserId),
                new NotificationContent(
                    NotificationType.Warning,
                    OverdueTitle,
                    message,
                    NotificationTargets.Loans,
                    NotificationTargets.LoansActive,
                    loan.LoanCode));

            queued.Add((loan, info.FullName, info.Email, info.BookTitle, days, fine));
        }

        await db.SaveChangesAsync(ct);

        foreach (var item in queued)
        {
            await TryQueueEmailAsync(
                checked((int)item.Loan.UserId),
                item.Email,
                $"Thông báo sách quá hạn {item.Loan.LoanCode}",
                $"Xin chào {item.FullName},\n\n" +
                $"Phiếu mượn {item.Loan.LoanCode} cho sách \"{item.BookTitle}\" đã quá hạn {item.Days} ngày.\n" +
                $"Tiền phạt tạm tính hiện tại: {FormatMoney(item.Fine)}.\n" +
                "Vui lòng mang sách đến quầy thư viện để trả sớm nhất có thể.",
                $"loan-overdue:{item.Loan.LoanCode}",
                ct);
        }

        await tx.CommitAsync(ct);
        return overdueLoans.Count;
    }

    /// <summary>FR-NTF-03, BR-11: nhắc độc giả trước 2 ngày đến hạn trả (cửa sổ 0..2 ngày lịch VN).</summary>
    public async Task<int> SendDueRemindersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var todayVn = VietnamCalendar.ToLocalDate(now);
        var windowStartUtc = StartOfVietnamDayUtc(todayVn);
        var windowEndUtc = StartOfVietnamDayUtc(todayVn.AddDays(3));

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var candidates = await db.Loans
            .AsNoTracking()
            .Where(l => l.Status == LoanStatus.Borrowed && l.DueDate >= windowStartUtc && l.DueDate < windowEndUtc)
            .OrderBy(l => l.LoanId)
            .Select(l => new
            {
                l.UserId,
                l.LoanCode,
                l.DueDate,
                l.User!.FullName,
                l.User.Email,
                BookTitle = l.BookCopy!.Book!.Title
            })
            .ToListAsync(ct);

        if (candidates.Count == 0)
            return 0;

        var candidateCodes = candidates.Select(c => c.LoanCode).ToList();
        var existingNotifs = await db.Notifications
            .AsNoTracking()
            .Where(n => n.Title == DueReminderTitle
                && n.TargetRefId != null
                && candidateCodes.Contains(n.TargetRefId))
            .Select(n => new { n.TargetRefId, n.Message })
            .ToListAsync(ct);

        var added = new List<(int UserId, string Email, string FullName, string LoanCode, string BookTitle, DateOnly DueDateVn, int DaysLeft)>();
        foreach (var item in candidates)
        {
            if (LoanRules.IsOverdue(item.DueDate, now))
                continue;

            var dueDateVn = VietnamCalendar.ToLocalDate(item.DueDate);
            var dueMarker = $"hạn {dueDateVn:dd/MM/yyyy}";
            if (existingNotifs.Any(n => n.TargetRefId == item.LoanCode && n.Message.Contains(dueMarker, StringComparison.Ordinal)))
                continue;

            var daysLeft = dueDateVn.DayNumber - todayVn.DayNumber;
            var whenText = daysLeft == 0 ? "hôm nay" : $"còn {daysLeft} ngày";
            var message = TruncateMessage(
                $"Sách \"{item.BookTitle}\" (phiếu {item.LoanCode}) sắp đến hạn trả ({whenText}, {dueMarker}).");

            var userId = checked((int)item.UserId);
            notifications.Add(
                userId,
                new NotificationContent(
                    NotificationType.Warning,
                    DueReminderTitle,
                    message,
                    NotificationTargets.Loans,
                    NotificationTargets.LoansActive,
                    item.LoanCode));

            added.Add((userId, item.Email, item.FullName, item.LoanCode, item.BookTitle, dueDateVn, daysLeft));
        }

        if (added.Count == 0)
            return 0;

        await db.SaveChangesAsync(ct);

        foreach (var item in added)
        {
            var whenText = item.DaysLeft == 0 ? "hôm nay" : $"còn {item.DaysLeft} ngày";
            await TryQueueEmailAsync(
                item.UserId,
                item.Email,
                $"Nhắc hạn trả sách {item.LoanCode}",
                $"Xin chào {item.FullName},\n\n" +
                $"Sách \"{item.BookTitle}\" (phiếu {item.LoanCode}) sắp đến hạn trả ({whenText}, hạn {item.DueDateVn:dd/MM/yyyy}).\n" +
                "Bạn có thể trả tại quầy hoặc gia hạn trên ứng dụng LIBERO nếu đủ điều kiện.",
                $"loan-due-reminder:{item.LoanCode}:{item.DueDateVn:yyyy-MM-dd}",
                ct);
        }

        await tx.CommitAsync(ct);
        return added.Count;
    }

    /// <summary>FR-NTF-03, BR-11: nhắc độc giả có đơn đặt giữ sắp hết hạn trong vòng 12 giờ tới.</summary>
    public async Task<int> SendReservationExpiryRemindersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var cutoff = now.AddHours(12);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var candidates = await db.Reservations
            .AsNoTracking()
            .Where(r => (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ExpirationDate > now
                && r.ExpirationDate <= cutoff)
            .OrderBy(r => r.ReservationId)
            .Select(r => new
            {
                r.UserId,
                r.ReservationCode,
                r.ExpirationDate,
                r.User!.FullName,
                r.User.Email,
                BookTitle = r.Book!.Title
            })
            .ToListAsync(ct);

        if (candidates.Count == 0)
            return 0;

        var candidateCodes = candidates.Select(c => c.ReservationCode).ToList();
        var alreadyNotified = (await db.Notifications
            .AsNoTracking()
            .Where(n => n.Title == ReservationExpiringTitle
                && n.TargetRefId != null
                && candidateCodes.Contains(n.TargetRefId))
            .Select(n => n.TargetRefId!)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var added = new List<(int UserId, string Email, string FullName, string ReservationCode, string BookTitle, DateTimeOffset ExpiresAt)>();
        foreach (var item in candidates)
        {
            if (alreadyNotified.Contains(item.ReservationCode))
                continue;

            var expiresLocal = item.ExpirationDate.ToOffset(VietnamCalendar.Offset);
            var message = TruncateMessage(
                $"Đơn đặt giữ {item.ReservationCode} (\"{item.BookTitle}\") sắp hết hạn lúc {expiresLocal:HH:mm dd/MM/yyyy}. Vui lòng đến quầy nhận sách.");

            var userId = checked((int)item.UserId);
            notifications.Add(
                userId,
                new NotificationContent(
                    NotificationType.Warning,
                    ReservationExpiringTitle,
                    message,
                    NotificationTargets.Reservations,
                    TargetRefId: item.ReservationCode));

            added.Add((userId, item.Email, item.FullName, item.ReservationCode, item.BookTitle, item.ExpirationDate));
        }

        if (added.Count == 0)
            return 0;

        await db.SaveChangesAsync(ct);

        foreach (var item in added)
        {
            var expiresLocal = item.ExpiresAt.ToOffset(VietnamCalendar.Offset);
            await TryQueueEmailAsync(
                item.UserId,
                item.Email,
                $"Đơn đặt giữ {item.ReservationCode} sắp hết hạn",
                $"Xin chào {item.FullName},\n\n" +
                $"Đơn đặt giữ {item.ReservationCode} cho sách \"{item.BookTitle}\" sẽ hết hạn lúc {expiresLocal:HH:mm dd/MM/yyyy} (giờ Việt Nam).\n" +
                "Vui lòng đến quầy thư viện nhận sách trước thời hạn trên.",
                $"reservation-expiring:{item.ReservationCode}",
                ct);
        }

        await tx.CommitAsync(ct);
        return added.Count;
    }

    private async Task TryQueueEmailAsync(
        int userId, string? email, string subject, string body, string dedupeKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
            return;

        var trimmed = email.Trim();
        if (trimmed.Length > EmailMessage.MaxAddress || !MailAddress.TryCreate(trimmed, out var parsed) || parsed.Address != trimmed)
        {
            logger.LogWarning("Email độc giả {UserId} không hợp lệ nên bỏ qua gửi {DedupeKey}.", userId, dedupeKey);
            return;
        }

        try
        {
            await emailSender.QueueAsync(new EmailMessage(trimmed, subject, body, userId, dedupeKey), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // D-29: lỗi xếp hàng email không làm hỏng transaction của job.
            logger.LogWarning(ex, "Không xếp được email {DedupeKey} cho độc giả {UserId}.", dedupeKey, userId);
        }
    }

    private static DateTimeOffset StartOfVietnamDayUtc(DateOnly date)
        => new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), VietnamCalendar.Offset).ToUniversalTime();

    private static string TruncateMessage(string message)
        => message.Length <= NotificationContent.MaxMessage ? message : message[..(NotificationContent.MaxMessage - 3)] + "...";

    private static string FormatMoney(decimal amount)
        => string.Format(CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + " ₫";
}

