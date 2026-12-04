namespace LIBERO.Api.Notifications;

/// <summary>
/// Bản mặc định khi chưa có worker gửi email (BE-009): chỉ ghi log, <b>không gửi và không lưu</b>. Không bao giờ ghi nội dung email
/// (có thể là mã OTP) vào log; địa chỉ nhận được che bớt vì là dữ liệu cá nhân.
/// </summary>
public sealed partial class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task<bool> QueueAsync(EmailMessage message, CancellationToken ct = default)
    {
        message.Validate();
        LogQueued(logger, Mask(message.To), message.Subject, message.DedupeKey);
        return Task.FromResult(true);
    }

    internal static string Mask(string address)
    {
        var at = address.IndexOf('@');
        return at <= 0 ? "***" : address[0] + "***" + address[at..];
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Email chưa được gửi thật (bản log): tới {Recipient}, chủ đề \"{Subject}\", khóa chống trùng {DedupeKey}.")]
    private static partial void LogQueued(ILogger logger, string recipient, string subject, string? dedupeKey);
}
