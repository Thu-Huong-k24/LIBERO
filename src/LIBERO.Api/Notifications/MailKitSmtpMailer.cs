using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MailAddress = System.Net.Mail.MailAddress;
using LIBERO.Api.Domain;

namespace LIBERO.Api.Notifications;

/// <summary>Gửi ngay một email qua SMTP. Khác <see cref="IEmailSender"/> (chỉ xếp hàng): lớp này là đường truyền mà worker outbox và nút gửi thử dùng.</summary>
public interface ISmtpMailer
{
    /// <exception cref="ArgumentException">Email sai (lỗi lập trình ở nơi gọi).</exception>
    /// <exception cref="SmtpDeliveryException">Chưa cấu hình SMTP hoặc máy chủ lỗi; nơi gọi ghi nhận và thử lại lượt sau.</exception>
    /// <exception cref="OperationCanceledException">Nơi gọi hủy.</exception>
    Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken ct = default);
}

/// <summary>Lỗi gửi SMTP. Thông điệp không chứa mật khẩu hay nội dung email nên ghi được vào <c>email_outbox.last_error</c> và trả cho Admin.</summary>
public sealed class SmtpDeliveryException(string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>
    /// true: lỗi cấu hình (thiếu máy chủ/địa chỉ gửi, App Password không giải mã được hoặc bị từ chối, máy chủ không hỗ trợ đăng nhập/STARTTLS),
    /// thử lại không ích gì cho tới khi Admin sửa.
    /// </summary>
    public bool IsConfigurationError { get; init; }
}

/// <summary>
/// BE-009: gửi email bằng MailKit (STARTTLS khi bật SSL, FR-NTF-03). Mỗi lần gửi mở một kết nối mới rồi đóng nên đăng ký singleton an toàn.
/// Không ghi nội dung email (có thể chứa OTP) hay mật khẩu vào log; địa chỉ nhận được che bớt.
/// </summary>
public sealed partial class MailKitSmtpMailer(ILogger<MailKitSmtpMailer> logger) : ISmtpMailer
{
    public const string NotConfiguredMessage = "Chưa cấu hình máy chủ SMTP hoặc địa chỉ gửi.";
    public const string NoAuthMessage = "Máy chủ SMTP không hỗ trợ đăng nhập; bỏ App Password hoặc kiểm tra máy chủ/cổng.";

    public async Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        message.Validate();
        if (!IsConfigured(settings))
            throw new SmtpDeliveryException(NotConfiguredMessage) { IsConfigurationError = true };

        var mime = BuildMessage(settings, message);
        var seconds = Math.Max(1, settings.TimeoutSeconds);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));

        using var client = new SmtpClient { Timeout = seconds * 1000 };
        try
        {
            await client.ConnectAsync(settings.Host.Trim(), settings.Port, ResolveSecurity(settings.EnableSsl, settings.Port), timeout.Token);
            if (!string.IsNullOrEmpty(settings.Password))
            {
                if (client.AuthenticationMechanisms.Count == 0)
                    throw Fail(NoAuthMessage, null, message, configurationError: true);
                await client.AuthenticateAsync(settings.SenderEmail.Trim(), settings.Password, timeout.Token);
            }
            await client.SendAsync(mime, timeout.Token);
            await client.DisconnectAsync(true, timeout.Token);
            LogSent(logger, LoggingEmailSender.Mask(message.To), message.Subject);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
        {
            throw Fail($"Máy chủ SMTP không phản hồi sau {seconds} giây.", ex, message);
        }
        catch (AuthenticationException ex)
        {
            throw Fail("Máy chủ SMTP từ chối đăng nhập (sai địa chỉ gửi hoặc App Password).", ex, message, configurationError: true);
        }
        catch (NotSupportedException ex)
        {
            // Bật SSL nhưng máy chủ không hỗ trợ STARTTLS (hoặc cơ chế xác thực): từ chối gửi bản rõ.
            throw Fail("Máy chủ SMTP không hỗ trợ kết nối bảo mật (STARTTLS) theo cấu hình.", ex, message, configurationError: true);
        }
        catch (Exception ex) when (ex is SmtpCommandException or SmtpProtocolException or IOException
                                       or System.Net.Sockets.SocketException or SslHandshakeException or ServiceNotConnectedException)
        {
            throw Fail($"Gửi email qua SMTP thất bại: {ex.GetType().Name}.", ex, message);
        }
    }

    /// <summary>Đủ máy chủ, cổng 1–65535 và địa chỉ gửi hợp lệ.</summary>
    public static bool IsConfigured(SmtpSettings settings)
        => !string.IsNullOrWhiteSpace(settings.Host)
           && settings.Port is >= 1 and <= 65535
           && EmailAddressRules.IsValid(settings.SenderEmail);

    /// <summary>Không mã hóa khi tắt SSL; cổng 465 dùng SSL ngay khi kết nối; còn lại bắt buộc STARTTLS (không lặng lẽ gửi bản rõ).</summary>
    public static SecureSocketOptions ResolveSecurity(bool enableSsl, int port)
        => !enableSsl ? SecureSocketOptions.None
            : port == 465 ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

    public static MimeMessage BuildMessage(SmtpSettings settings, EmailMessage message)
    {
        if (!MailboxAddress.TryParse(settings.SenderEmail?.Trim(), out var fromAddress))
            throw new SmtpDeliveryException(NotConfiguredMessage) { IsConfigurationError = true };
        if (!MailboxAddress.TryParse(message.To?.Trim(), out var toAddress))
            throw new ArgumentException("Địa chỉ người nhận không hợp lệ.", nameof(message));

        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.SenderName, fromAddress.Address));
        mime.To.Add(toAddress);
        mime.Subject = message.Subject;
        mime.Body = new TextPart(MimeKit.Text.TextFormat.Plain) { Text = message.Body };
        return mime;
    }

    /// <param name="configurationError">
    /// true cho lỗi chỉ hết khi Admin sửa cấu hình (sai App Password, máy chủ không hỗ trợ đăng nhập/STARTTLS): worker không tốn lượt thử của email.
    /// Lỗi mạng, hết thời gian, máy chủ từ chối lệnh là lỗi tạm thời (false).
    /// </param>
    private SmtpDeliveryException Fail(string reason, Exception? inner, EmailMessage message, bool configurationError = false)
    {
        LogFailed(logger, LoggingEmailSender.Mask(message.To), reason);
        return new SmtpDeliveryException(reason, inner) { IsConfigurationError = configurationError };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Đã gửi email tới {Recipient}, chủ đề \"{Subject}\".")]
    private static partial void LogSent(ILogger logger, string recipient, string subject);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gửi email tới {Recipient} thất bại: {Reason}")]
    private static partial void LogFailed(ILogger logger, string recipient, string reason);
}
