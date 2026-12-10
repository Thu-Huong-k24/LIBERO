using LIBERO.Api.Domain;

namespace LIBERO.Api.Notifications;

public static class EmailSenderExtensions
{
    /// <summary>
    /// Xếp email nếu địa chỉ hợp lệ; lỗi xếp hàng chỉ ghi log, không làm hỏng giao dịch nghiệp vụ đang chạy (D-29).
    /// Dùng chung cho đặt giữ và các tác vụ nền; trước đây mỗi nơi tự viết lại phần kiểm địa chỉ và bắt lỗi này.
    /// </summary>
    /// <returns><c>true</c> nếu đã xếp hàng (hoặc trùng <c>DedupeKey</c> nên bỏ qua); <c>false</c> nếu địa chỉ sai hoặc xếp hàng lỗi.</returns>
    public static async Task<bool> TryQueueAsync(
        this IEmailSender sender, string? to, Func<string, EmailMessage> build, ILogger logger, CancellationToken ct)
    {
        if (!EmailAddressRules.IsValid(to))
        {
            if (!string.IsNullOrWhiteSpace(to))
                logger.LogWarning("Bỏ qua email vì địa chỉ người nhận không hợp lệ ({Recipient}).", LoggingEmailSender.Mask(to.Trim()));
            return false;
        }

        var message = build(to!.Trim());
        try
        {
            await sender.QueueAsync(message, ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Không xếp được email {DedupeKey}.", message.DedupeKey);
            return false;
        }
    }
}
