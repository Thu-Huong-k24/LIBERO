using System.Net;
using System.Net.Sockets;
using LIBERO.Api.Notifications;
using LIBERO.Api.Tests.Infrastructure;
using MailKit.Security;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>BE-009 phần 1: phần không cần máy chủ SMTP của <see cref="MailKitSmtpMailer"/> (FR-NTF-03, BR-11, NFR-05).</summary>
public class MailKitSmtpMailerTests
{
    private static readonly EmailMessage Sample = new("doc.gia@example.com", "Nhắc hạn trả sách", "Sách \"Lập trình C#\" đến hạn ngày 12/12/2026.");

    private static readonly MailKitSmtpMailer Mailer = new(NullLogger<MailKitSmtpMailer>.Instance);

    [Theory]
    [InlineData(false, 1025, SecureSocketOptions.None)]
    [InlineData(false, 587, SecureSocketOptions.None)]
    [InlineData(true, 587, SecureSocketOptions.StartTls)]
    [InlineData(true, 25, SecureSocketOptions.StartTls)]
    [InlineData(true, 465, SecureSocketOptions.SslOnConnect)]
    public void FR_NTF_03_ResolveSecurity_SslUsesStartTls_Port465UsesSslOnConnect(bool enableSsl, int port, SecureSocketOptions expected)
        => Assert.Equal(expected, MailKitSmtpMailer.ResolveSecurity(enableSsl, port));

    [Fact]
    public void FR_NTF_03_BuildMessage_MapsSenderRecipientSubjectAndUtf8Body()
    {
        var mime = MailKitSmtpMailer.BuildMessage(
            new SmtpSettings { SenderEmail = " thuvien@example.com ", SenderName = "Thư viện LIBERO" }, Sample);

        var from = Assert.Single(mime.From.Mailboxes);
        Assert.Equal("thuvien@example.com", from.Address);
        Assert.Equal("Thư viện LIBERO", from.Name);
        Assert.Equal("doc.gia@example.com", Assert.Single(mime.To.Mailboxes).Address);
        Assert.Equal("Nhắc hạn trả sách", mime.Subject);
        var body = Assert.IsType<TextPart>(mime.Body);
        Assert.True(body.IsPlain);
        Assert.Equal(Sample.Body, body.Text);
    }

    [Theory]
    [InlineData("", 1025, "no-reply@libero.local")]
    [InlineData("localhost", 0, "no-reply@libero.local")]
    [InlineData("localhost", 70000, "no-reply@libero.local")]
    [InlineData("localhost", 1025, "")]
    [InlineData("localhost", 1025, "khong-phai-email")]
    public async Task BE_009_Send_NotConfigured_ThrowsConfigurationError_WithoutConnecting(string host, int port, string sender)
    {
        var ex = await Assert.ThrowsAsync<SmtpDeliveryException>(
            () => Mailer.SendAsync(new SmtpSettings { Host = host, Port = port, SenderEmail = sender, EnableSsl = false }, Sample));

        Assert.True(ex.IsConfigurationError);
        Assert.Equal(MailKitSmtpMailer.NotConfiguredMessage, ex.Message);
    }

    [Fact]
    public async Task BE_009_Send_InvalidMessage_ThrowsArgumentException()
    {
        var settings = new SmtpSettings { Host = "localhost", Port = 1025, SenderEmail = "no-reply@libero.local", EnableSsl = false };

        await Assert.ThrowsAsync<ArgumentException>(() => Mailer.SendAsync(settings, Sample with { To = "sai địa chỉ" }));
    }

    [Fact]
    public void CR_36_BuildMessage_MimeKitUnparseableAddress_ThrowsArgumentException_NotParseException()
    {
        var settings = new SmtpSettings { Host = "localhost", Port = 1025, SenderEmail = "no-reply@libero.local", EnableSsl = false };

        Assert.Throws<ArgumentException>(() => MailKitSmtpMailer.BuildMessage(settings, Sample with { To = "\"hong@example.com" }));
    }

    [Fact]
    public async Task BE_009_Send_ServerUnreachable_ThrowsDeliveryError_NotConfigurationError_AndHidesPassword()
    {
        var port = FreeTcpPort();
        var settings = new SmtpSettings
        {
            Host = "127.0.0.1", Port = port, SenderEmail = "no-reply@libero.local", EnableSsl = false,
            Password = "app-password-bi-mat", TimeoutSeconds = 5
        };

        var ex = await Assert.ThrowsAsync<SmtpDeliveryException>(() => Mailer.SendAsync(settings, Sample));

        Assert.False(ex.IsConfigurationError);
        Assert.DoesNotContain("app-password-bi-mat", ex.Message);
        Assert.DoesNotContain(Sample.Body, ex.Message);
    }

    [Fact]
    public async Task BE_009_Send_ServerSilent_TimesOut_AsDeliveryError()
    {
        // Máy chủ nhận kết nối nhưng không bao giờ gửi lời chào SMTP.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var settings = new SmtpSettings { Host = "127.0.0.1", Port = port, SenderEmail = "no-reply@libero.local", EnableSsl = false, TimeoutSeconds = 1 };

        var ex = await Assert.ThrowsAsync<SmtpDeliveryException>(() => Mailer.SendAsync(settings, Sample));

        Assert.False(ex.IsConfigurationError);
    }

    [Fact]
    public async Task BE_009_Send_CallerCancels_ThrowsOperationCanceled_NotDeliveryError()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var settings = new SmtpSettings { Host = "127.0.0.1", Port = port, SenderEmail = "no-reply@libero.local", EnableSsl = false, TimeoutSeconds = 30 };
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Mailer.SendAsync(settings, Sample, cts.Token));
    }

    // Review PR-29 #1: sai App Password hoặc máy chủ không hỗ trợ đăng nhập là lỗi cấu hình, không phải lỗi tạm thời.

    [Fact]
    public async Task BE_009_Send_WrongAppPassword_IsConfigurationError_AndHidesPassword()
    {
        await using var server = new FakeSmtpServer(FakeSmtpServer.Mode.RejectAuth);
        var settings = new SmtpSettings
        {
            Host = "127.0.0.1", Port = server.Port, SenderEmail = "no-reply@libero.local", EnableSsl = false,
            Password = "app-password-sai", TimeoutSeconds = 5
        };

        var ex = await Assert.ThrowsAsync<SmtpDeliveryException>(() => Mailer.SendAsync(settings, Sample));

        Assert.True(ex.IsConfigurationError);
        Assert.DoesNotContain("app-password-sai", ex.Message);
    }

    [Fact]
    public async Task BE_009_Send_PasswordSet_ButServerHasNoAuth_IsConfigurationError()
    {
        await using var server = new FakeSmtpServer(FakeSmtpServer.Mode.NoAuth);
        var settings = new SmtpSettings
        {
            Host = "127.0.0.1", Port = server.Port, SenderEmail = "no-reply@libero.local", EnableSsl = false,
            Password = "abcd efgh", TimeoutSeconds = 5
        };

        var ex = await Assert.ThrowsAsync<SmtpDeliveryException>(() => Mailer.SendAsync(settings, Sample));

        Assert.True(ex.IsConfigurationError);
        Assert.Equal(MailKitSmtpMailer.NoAuthMessage, ex.Message);
    }

    private static int FreeTcpPort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
