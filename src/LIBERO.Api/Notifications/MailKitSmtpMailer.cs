using MailAddress = System.Net.Mail.MailAddress;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace LIBERO.Api.Notifications;

/// <summary>Gửi ngay một email qua SMTP. Khác <see cref="IEmailSender"/> (chỉ xếp hàng): lớp này là "đường truyền" mà worker gửi outbox dùng.</summary>
public interface ISmtpMailer
{
    /// <exception cref="ArgumentException">Email sai (lỗi lập trình ở nơi gọi).</exception>
    /// <exception cref="SmtpDeliveryException">Chưa cấu hình SMTP hoặc máy chủ lỗi; nơi gọi ghi nhận và thử lại lượt sau.</exception>
    /// <exception cref="OperationCanceledException">Nơi gọi hủy.</exception>
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>Lỗi gửi SMTP. Thông điệp không chứa mật khẩu hay nội dung email nên ghi được vào <c>email_outbox.last_error</c>.</summary>
public sealed class SmtpDeliveryException(string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>true: lỗi cấu hình (thiếu máy chủ/địa chỉ gửi), thử lại cũng không ích gì cho tới khi Admin sửa cấu hình.</summary>
    public bool IsConfigurationError { get; init; }
}

/// <summary>
/// BE-009 phần 1: gửi email bằng MailKit (STARTTLS khi bật SSL, FR-NTF-03). Mỗi lần gửi mở một kết nối mới rồi đóng, nên đăng ký
/// singleton an toàn. Không ghi nội dung email (có thể chứa OTP) hay mật khẩu vào log; địa chỉ nhận được che bớt.
/// Chưa nối vào luồng nghiệp vụ: giao dịch vẫn chỉ xếp hàng qua <see cref="IEmailSender"/> (D-29), worker gửi outbox là BE-009 phần 2.
/// </summary>
public sealed partial class MailKitSmtpMailer(IOptions<SmtpOptions> options, ILogger<MailKitSmtpMailer> logger) : ISmtpMailer
{
    public const string NotConfiguredMessage = "Chưa cấu hình máy chủ SMTP hoặc địa chỉ gửi.";

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        message.Validate();
        var settings = options.Value;
        EnsureConfigured(settings);

        var mime = BuildMessage(settings, message);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, settings.TimeoutSeconds)));

        using var client = new SmtpClient { Timeout = Math.Max(1, settings.TimeoutSeconds) * 1000 };
        try
        {
            await client.ConnectAsync(settings.Host.Trim(), settings.Port, ResolveSecurity(settings.EnableSsl, settings.Port), timeout.Token);
            if (!string.IsNullOrEmpty(settings.Password))
                await client.AuthenticateAsync(settings.SenderEmail.Trim(), settings.Password, timeout.Token);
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
            throw Fail($"Máy chủ SMTP không phản hồi sau {settings.TimeoutSeconds} giây.", ex, message);
        }
        catch (AuthenticationException ex)
        {
            throw Fail("Máy chủ SMTP từ chối đăng nhập (sai địa chỉ gửi hoặc App Password).", ex, message);
        }
        catch (NotSupportedException ex)
        {
            // Bật SSL nhưng máy chủ không hỗ trợ STARTTLS (hoặc cơ chế xác thực): từ chối gửi bản rõ.
            throw Fail("Máy chủ SMTP không hỗ trợ kết nối bảo mật (STARTTLS) theo cấu hình.", ex, message);
        }
        catch (Exception ex) when (ex is SmtpCommandException or SmtpProtocolException or IOException
                                       or System.Net.Sockets.SocketException or SslHandshakeException or ServiceNotConnectedException)
        {
            throw Fail($"Gửi email qua SMTP thất bại: {ex.GetType().Name}.", ex, message);
        }
    }

    /// <summary>Không mã hóa khi tắt SSL; cổng 465 dùng SSL ngay khi kết nối; còn lại bắt buộc STARTTLS (không lặng lẽ gửi bản rõ).</summary>
    public static SecureSocketOptions ResolveSecurity(bool enableSsl, int port)
        => !enableSsl ? SecureSocketOptions.None
            : port == 465 ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

    public static MimeMessage BuildMessage(SmtpOptions settings, EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.SenderName, settings.SenderEmail.Trim()));
        mime.To.Add(MailboxAddress.Parse(message.To.Trim()));
        mime.Subject = message.Subject;
        mime.Body = new TextPart(MimeKit.Text.TextFormat.Plain) { Text = message.Body };
        return mime;
    }

    private static void EnsureConfigured(SmtpOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Host)
            || settings.Port is < 1 or > 65535
            || string.IsNullOrWhiteSpace(settings.SenderEmail)
            || !MailAddress.TryCreate(settings.SenderEmail.Trim(), out _))
        {
            throw new SmtpDeliveryException(NotConfiguredMessage) { IsConfigurationError = true };
        }
    }

    private SmtpDeliveryException Fail(string reason, Exception inner, EmailMessage message)
    {
        LogFailed(logger, LoggingEmailSender.Mask(message.To), reason);
        return new SmtpDeliveryException(reason, inner);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Đã gửi email tới {Recipient}, chủ đề \"{Subject}\".")]
    private static partial void LogSent(ILogger logger, string recipient, string subject);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gửi email tới {Recipient} thất bại: {Reason}")]
    private static partial void LogFailed(ILogger logger, string recipient, string reason);
}
