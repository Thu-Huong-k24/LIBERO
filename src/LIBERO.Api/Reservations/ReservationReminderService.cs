using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Reservations;

/// <summary>
/// BE-309, FR-NTF-03, BR-11: nhắc độc giả có đơn đặt giữ sắp hết hạn trong vòng 12 giờ tới, mỗi đơn một lần.
/// Thuộc module Reservations (module Jobs chỉ lập lịch). Email xếp hàng qua <see cref="IEmailSender"/> với DedupeKey (D-29).
/// </summary>
public sealed class ReservationReminderService(
    LiberoDbContext db,
    INotificationService notifications,
    IEmailSender emailSender,
    TimeProvider clock,
    ILogger<ReservationReminderService> logger)
{
    public const string ReservationExpiringTitle = "Đơn đặt giữ sắp hết hạn";
    public static readonly TimeSpan ReminderWindow = TimeSpan.FromHours(12);

    public async Task<int> SendReservationExpiryRemindersAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var cutoff = now + ReminderWindow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var candidates = await db.Reservations
            .AsNoTracking()
            .Where(r => (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ExpirationDate > now
                && r.ExpirationDate <= cutoff)
            .OrderBy(r => r.ReservationId)
            .Select(r => new { r.UserId, r.ReservationCode, r.Status, r.ExpirationDate, r.User!.FullName, r.User.Email, BookTitle = r.Book!.Title })
            .ToListAsync(ct);
        if (candidates.Count == 0)
            return 0;

        var candidateCodes = candidates.Select(c => c.ReservationCode).ToList();
        var alreadyNotified = (await db.Notifications
                .AsNoTracking()
                .Where(n => n.Title == ReservationExpiringTitle && n.TargetRefId != null && candidateCodes.Contains(n.TargetRefId))
                .Select(n => n.TargetRefId!)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var added = new List<(int UserId, string Email, string FullName, string ReservationCode, ReservationStatus Status, string BookTitle, DateTimeOffset ExpiresAt)>();
        foreach (var item in candidates)
        {
            if (alreadyNotified.Contains(item.ReservationCode))
                continue;

            var expiresLocal = item.ExpirationDate.ToOffset(VietnamCalendar.Offset);
            var userId = checked((int)item.UserId);
            // BR-13: chỉ đơn Confirmed mới nhắc đến quầy nhận sách; đơn Pending còn đang chờ thủ thư xác nhận.
            var notificationMessage = item.Status == ReservationStatus.Confirmed
                ? $"Đơn đặt giữ {item.ReservationCode} (\"{item.BookTitle}\") sắp hết hạn lúc {expiresLocal:HH:mm dd/MM/yyyy}. Vui lòng đến quầy nhận sách."
                : $"Đơn đặt giữ {item.ReservationCode} (\"{item.BookTitle}\") đang chờ xác nhận và sẽ hết hạn lúc {expiresLocal:HH:mm dd/MM/yyyy}.";
            notifications.Add(
                userId,
                new NotificationContent(
                    NotificationType.Warning,
                    ReservationExpiringTitle,
                    NotificationContent.FitMessage(notificationMessage),
                    NotificationTargets.Reservations,
                    TargetRefId: item.ReservationCode));

            added.Add((userId, item.Email, item.FullName, item.ReservationCode, item.Status, item.BookTitle, item.ExpirationDate));
        }

        if (added.Count == 0)
            return 0;

        await db.SaveChangesAsync(ct);

        foreach (var item in added)
        {
            var expiresLocal = item.ExpiresAt.ToOffset(VietnamCalendar.Offset);
            var emailBody = item.Status == ReservationStatus.Confirmed
                ? $"Xin chào {item.FullName},\n\n" +
                  $"Đơn đặt giữ {item.ReservationCode} cho sách \"{item.BookTitle}\" sẽ hết hạn lúc {expiresLocal:HH:mm dd/MM/yyyy} (giờ Việt Nam).\n" +
                  "Vui lòng đến quầy thư viện nhận sách trước thời hạn trên."
                : $"Xin chào {item.FullName},\n\n" +
                  $"Đơn đặt giữ {item.ReservationCode} cho sách \"{item.BookTitle}\" đang chờ thủ thư xác nhận và sẽ hết hạn lúc {expiresLocal:HH:mm dd/MM/yyyy} (giờ Việt Nam).\n" +
                  "Vui lòng chờ xác nhận trước khi đến quầy nhận sách hoặc liên hệ thủ thư nếu cần hỗ trợ.";
            await emailSender.TryQueueAsync(item.Email, to => new EmailMessage(
                to,
                $"Đơn đặt giữ {item.ReservationCode} sắp hết hạn",
                emailBody,
                item.UserId,
                $"reservation-expiring:{item.ReservationCode}"), logger, ct);
        }

        await tx.CommitAsync(ct);
        return added.Count;
    }
}
