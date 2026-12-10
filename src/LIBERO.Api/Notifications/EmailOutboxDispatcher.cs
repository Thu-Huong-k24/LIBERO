using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Notifications;

/// <param name="Sent">Số email gửi thành công.</param>
/// <param name="Retried">Số email lỗi tạm thời, hẹn gửi lại.</param>
/// <param name="Failed">Số email bỏ hẳn (hết lượt thử hoặc dữ liệu sai), đã báo Admin.</param>
/// <param name="NotConfigured">SMTP chưa cấu hình/không giải mã được App Password: không chạm dòng nào, không tốn lượt thử.</param>
public sealed record OutboxDispatchResult(int Sent, int Retried, int Failed, bool NotConfigured)
{
    public static OutboxDispatchResult Skipped { get; } = new(0, 0, 0, true);
}

/// <summary>
/// BE-009 (D-29): gửi các dòng <c>Pending</c> đã tới hạn của <c>email_outbox</c>. Mỗi email chạy trong một transaction riêng: khóa đúng dòng đó
/// bằng <c>FOR UPDATE SKIP LOCKED</c> (hai worker chạy song song không gửi trùng), gửi, rồi đánh dấu kết quả. Transaction chỉ khóa dòng
/// outbox, không khóa sách/phiếu/độc giả, nên SMTP chậm không chặn giao dịch nghiệp vụ (BR-38) và lỗi SMTP không làm hỏng giao dịch đã commit.
/// <list type="bullet">
/// <item>Thành công: <c>Sent</c>, <c>sent_at</c>, xóa <c>body</c> (có thể là OTP).</item>
/// <item>Lỗi tạm thời: tăng <c>attempts</c>, ghi <c>last_error</c>, hẹn lại sau 1 / 5 / 15 / 60 phút; tới <see cref="MaxAttempts"/> lần thì <c>Failed</c>.</item>
/// <item><c>Failed</c> (hết lượt hoặc địa chỉ/nội dung sai): xóa <c>body</c> và báo Admin "Gửi email SMTP thất bại" trỏ tới tab Email SMTP (UC-15 [A1]).</item>
/// <item>SMTP chưa cấu hình: bỏ qua cả lượt, không tăng <c>attempts</c>, để email chờ tới khi Admin cấu hình.</item>
/// </list>
/// </summary>
public sealed partial class EmailOutboxDispatcher(
    LiberoDbContext db,
    ISmtpSettingsProvider settingsProvider,
    ISmtpMailer mailer,
    INotificationService notifications,
    TimeProvider clock,
    ILogger<EmailOutboxDispatcher> logger)
{
    public const int MaxAttempts = 5;
    public const string FailureTitle = "Gửi email SMTP thất bại";
    internal const int MaxLastError = 500;

    /// <summary>Khoảng chờ trước lần thử thứ (attempts + 1), theo số lần đã thử.</summary>
    public static readonly TimeSpan[] Backoff = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60)];

    private const string ClaimSql = """
        SELECT * FROM email_outbox
        WHERE status = 'Pending' AND next_attempt_at <= {0}
        ORDER BY next_attempt_at, email_id
        LIMIT 1
        FOR UPDATE SKIP LOCKED
        """;

    public async Task<OutboxDispatchResult> DispatchDueAsync(int batchSize, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);

        SmtpSettings settings;
        try
        {
            settings = await settingsProvider.GetAsync(ct);
        }
        catch (SmtpDeliveryException ex)
        {
            LogNotConfigured(logger, ex.Message);
            return OutboxDispatchResult.Skipped;
        }

        if (!MailKitSmtpMailer.IsConfigured(settings))
        {
            LogNotConfigured(logger, MailKitSmtpMailer.NotConfiguredMessage);
            return OutboxDispatchResult.Skipped;
        }

        int sent = 0, retried = 0, failed = 0;
        for (var i = 0; i < batchSize; i++)
        {
            var outcome = await DispatchOneAsync(settings, ct);
            if (outcome is null)
                break;
            switch (outcome.Value)
            {
                case EmailStatus.Sent: sent++; break;
                case EmailStatus.Pending: retried++; break;
                case EmailStatus.Failed: failed++; break;
            }
        }

        return new OutboxDispatchResult(sent, retried, failed, false);
    }

    /// <returns>Trạng thái mới của email vừa xử lý; null nếu không còn email tới hạn.</returns>
    private async Task<EmailStatus?> DispatchOneAsync(SmtpSettings settings, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var now = clock.GetUtcNow();
            var row = (await db.EmailOutbox.FromSqlRaw(ClaimSql, now).ToListAsync(ct)).FirstOrDefault();
            if (row is null)
            {
                await tx.CommitAsync(ct);
                return null;
            }

            try
            {
                await mailer.SendAsync(settings, new EmailMessage(row.ToAddress, row.Subject, row.Body ?? string.Empty), ct);
                row.Status = EmailStatus.Sent;
                row.SentAt = clock.GetUtcNow();
                row.Attempts++;
                row.Body = null;
                row.LastError = null;
            }
            catch (SmtpDeliveryException ex)
            {
                row.Attempts++;
                row.LastError = Truncate(ex.Message);
                if (row.Attempts >= MaxAttempts)
                    await MarkFailedAsync(row, ct);
                else
                    row.NextAttemptAt = clock.GetUtcNow() + Backoff[Math.Min(row.Attempts, Backoff.Length) - 1];
            }
            catch (ArgumentException)
            {
                // Địa chỉ/tiêu đề/nội dung sai: thử lại cũng không gửi được.
                row.Attempts++;
                row.LastError = "Email không hợp lệ (địa chỉ, tiêu đề hoặc nội dung), không thể gửi.";
                await MarkFailedAsync(row, ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return row.Status;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task MarkFailedAsync(EmailOutbox row, CancellationToken ct)
    {
        row.Status = EmailStatus.Failed;
        row.Body = null;
        LogFailed(logger, row.EmailId, row.Attempts);
        await notifications.AddForRoleAsync(UserRole.Admin, new NotificationContent(
            NotificationType.Error,
            FailureTitle,
            Truncate($"Không gửi được email \"{row.Subject}\" tới {LoggingEmailSender.Mask(row.ToAddress)} sau {row.Attempts} lần thử. " +
                     $"Lỗi: {row.LastError} Kiểm tra cấu hình SMTP.", NotificationContent.MaxMessage),
            NotificationTargets.Config,
            NotificationTargets.ConfigSmtp,
            IsImportant: true), ct);
    }

    private static string Truncate(string value, int max = MaxLastError) => value.Length <= max ? value : value[..max];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bỏ qua lượt gửi email outbox: {Reason}")]
    private static partial void LogNotConfigured(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Email outbox {EmailId} chuyển Failed sau {Attempts} lần thử.")]
    private static partial void LogFailed(ILogger logger, long emailId, int attempts);
}
