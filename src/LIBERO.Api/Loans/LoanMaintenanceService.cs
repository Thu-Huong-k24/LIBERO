using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Loans;

/// <summary>
/// Tác vụ định kỳ của phiếu mượn (BE-309, UC-20): đánh dấu quá hạn (FR-JOB-01, BR-17) và nhắc trả sách trước 2 ngày (FR-NTF-03, BR-11).
/// Thuộc module Loans để mọi chuyển trạng thái phiếu nằm một chỗ và đi qua <see cref="LoanStateMachine"/>; module Jobs chỉ lập lịch.
/// Mọi thao tác ghi chạy trong transaction có khóa hàng đúng thứ tự BR-38; email xếp hàng qua <see cref="IEmailSender"/> với DedupeKey (D-29).
/// </summary>
public sealed class LoanMaintenanceService(
    LiberoDbContext db,
    IBusinessParametersProvider parametersProvider,
    INotificationService notifications,
    IEmailSender emailSender,
    TimeProvider clock,
    ILogger<LoanMaintenanceService> logger)
{
    public const int BatchSize = 100;
    public const string OverdueTitle = "Sách mượn đã quá hạn";
    public const string DueReminderTitle = "Sách sắp đến hạn trả";

    /// <summary>
    /// FR-JOB-01, BR-17, BR-25: đánh dấu phiếu Borrowed quá ngày lịch Việt Nam sang Overdue theo từng lô có khóa (BR-38),
    /// tạo thông báo + email cho độc giả và thông báo tổng hợp cho thủ thư. Lỗi một lô không chặn các lô sau (UC-20 [E2]).
    /// </summary>
    public async Task<int> MarkOverdueLoansAsync(CancellationToken ct = default)
    {
        var todayVn = VietnamCalendar.ToLocalDate(clock.GetUtcNow());
        var startOfTodayUtc = VietnamCalendar.StartOfDayUtc(todayVn);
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

            try
            {
                totalMarked += await MarkOverdueBatchAsync(
                    candidates.Select(c => c.LoanId).ToList(),
                    candidates.Select(c => c.BookCopyId).ToList(),
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Lỗi khi đánh dấu quá hạn lô phiếu sau LoanId={Cursor}.", cursor);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }

            if (candidates.Count < BatchSize)
                break;

            cursor = candidates[^1].LoanId;
        }

        if (totalMarked > 0)
            await NotifyLibrariansAsync(totalMarked, todayVn, ct);

        return totalMarked;
    }

    private async Task<int> MarkOverdueBatchAsync(IReadOnlyCollection<long> loanIds, IReadOnlyCollection<long> copyIds, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // BR-38: khóa bản sao theo BookCopyId tăng dần trước rồi mới khóa phiếu theo LoanId tăng dần.
        await db.LockBookCopiesAsync(copyIds, ct);
        var lockedLoans = new List<Data.Entities.Loan>(loanIds.Count);
        foreach (var loanId in loanIds.Order())
        {
            if (await db.LockLoanAsync(loanId, ct) is { } loan)
                lockedLoans.Add(loan);
        }

        var now = clock.GetUtcNow();
        var parameters = await parametersProvider.GetAsync(ct);
        var overdueLoans = lockedLoans.Where(l => l.Status == LoanStatus.Borrowed && LoanRules.IsOverdue(l.DueDate, now)).ToList();
        if (overdueLoans.Count == 0)
            return 0;

        var infoByLoanId = await db.Loans
            .AsNoTracking()
            .Where(l => overdueLoans.Select(x => x.LoanId).Contains(l.LoanId))
            .Select(l => new { l.LoanId, l.User!.FullName, l.User.Email, BookTitle = l.BookCopy!.Book!.Title })
            .ToDictionaryAsync(x => x.LoanId, ct);

        var queued = new List<(Data.Entities.Loan Loan, string FullName, string Email, string BookTitle, int Days, decimal Fine)>(overdueLoans.Count);
        foreach (var loan in overdueLoans)
        {
            var next = LoanStateMachine.Apply(loan.Status, LoanEvent.MarkOverdue);
            if (!next.IsSuccess)
                continue;
            loan.Status = next.Value;

            var days = LoanRules.OverdueDays(loan.DueDate, now);
            var fine = LoanRules.ProvisionalFine(loan.DueDate, now, parameters.FineRate);
            var info = infoByLoanId[loan.LoanId];

            notifications.Add(
                checked((int)loan.UserId),
                new NotificationContent(
                    NotificationType.Warning,
                    OverdueTitle,
                    NotificationContent.FitMessage(
                        $"Sách \"{info.BookTitle}\" (phiếu {loan.LoanCode}) đã quá hạn {days} ngày. Phạt tạm tính: {Violations.Money(fine)}. Vui lòng trả sách tại quầy thủ thư."),
                    NotificationTargets.Loans,
                    NotificationTargets.LoansActive,
                    loan.LoanCode));

            queued.Add((loan, info.FullName, info.Email, info.BookTitle, days, fine));
        }

        await db.SaveChangesAsync(ct);

        foreach (var item in queued)
        {
            var userId = checked((int)item.Loan.UserId);
            await emailSender.TryQueueAsync(item.Email, to => new EmailMessage(
                to,
                $"Thông báo sách quá hạn {item.Loan.LoanCode}",
                $"Xin chào {item.FullName},\n\n" +
                $"Phiếu mượn {item.Loan.LoanCode} cho sách \"{item.BookTitle}\" đã quá hạn {item.Days} ngày.\n" +
                $"Tiền phạt tạm tính hiện tại: {Violations.Money(item.Fine)}.\n" +
                "Vui lòng mang sách đến quầy thư viện để trả sớm nhất có thể.",
                userId,
                $"loan-overdue:{item.Loan.LoanCode}"), logger, ct);
        }

        await tx.CommitAsync(ct);
        return queued.Count;
    }

    private async Task NotifyLibrariansAsync(int totalMarked, DateOnly todayVn, CancellationToken ct)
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

    /// <summary>FR-NTF-03, BR-11: nhắc độc giả trước 2 ngày đến hạn trả (cửa sổ 0..2 ngày lịch VN), mỗi phiếu một lần cho mỗi hạn trả.</summary>
    public async Task<int> SendDueRemindersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var todayVn = VietnamCalendar.ToLocalDate(now);
        var windowStartUtc = VietnamCalendar.StartOfDayUtc(todayVn);
        var windowEndUtc = VietnamCalendar.StartOfDayUtc(todayVn.AddDays(3));

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var candidates = await db.Loans
            .AsNoTracking()
            .Where(l => l.Status == LoanStatus.Borrowed && l.DueDate >= windowStartUtc && l.DueDate < windowEndUtc)
            .OrderBy(l => l.LoanId)
            .Select(l => new { l.UserId, l.LoanCode, l.DueDate, l.User!.FullName, l.User.Email, BookTitle = l.BookCopy!.Book!.Title })
            .ToListAsync(ct);
        if (candidates.Count == 0)
            return 0;

        var candidateCodes = candidates.Select(c => c.LoanCode).ToList();
        var existingNotifs = await db.Notifications
            .AsNoTracking()
            .Where(n => n.Title == DueReminderTitle && n.TargetRefId != null && candidateCodes.Contains(n.TargetRefId))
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
            var userId = checked((int)item.UserId);
            notifications.Add(
                userId,
                new NotificationContent(
                    NotificationType.Warning,
                    DueReminderTitle,
                    NotificationContent.FitMessage($"Sách \"{item.BookTitle}\" (phiếu {item.LoanCode}) sắp đến hạn trả ({WhenText(daysLeft)}, {dueMarker})."),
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
            await emailSender.TryQueueAsync(item.Email, to => new EmailMessage(
                to,
                $"Nhắc hạn trả sách {item.LoanCode}",
                $"Xin chào {item.FullName},\n\n" +
                $"Sách \"{item.BookTitle}\" (phiếu {item.LoanCode}) sắp đến hạn trả ({WhenText(item.DaysLeft)}, hạn {item.DueDateVn:dd/MM/yyyy}).\n" +
                "Bạn có thể trả tại quầy hoặc gia hạn trên ứng dụng LIBERO nếu đủ điều kiện.",
                item.UserId,
                $"loan-due-reminder:{item.LoanCode}:{item.DueDateVn:yyyy-MM-dd}"), logger, ct);
        }

        await tx.CommitAsync(ct);
        return added.Count;
    }

    private static string WhenText(int daysLeft) => daysLeft == 0 ? "hôm nay" : $"còn {daysLeft} ngày";
}
