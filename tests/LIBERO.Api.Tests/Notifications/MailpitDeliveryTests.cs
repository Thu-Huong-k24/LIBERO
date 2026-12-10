using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using LIBERO.Api.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>Mailpit chạy bằng Testcontainers (cùng image với <c>docker compose --profile mail</c>).</summary>
public sealed class MailpitFixture : IAsyncLifetime
{
    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;

    private readonly IContainer _container = new ContainerBuilder("axllent/mailpit:latest")
        .WithPortBinding(SmtpPort, true)
        .WithPortBinding(HttpPort, true)
        // Nhận mọi tài khoản/mật khẩu (không mã hóa) để test được nhánh có App Password; Mailpit không kiểm mật khẩu.
        .WithEnvironment("MP_SMTP_AUTH_ACCEPT_ANY", "1")
        .WithEnvironment("MP_SMTP_AUTH_ALLOW_INSECURE", "1")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(HttpPort).ForPath("/api/v1/info")))
        .Build();

    public string Host => _container.Hostname;

    public int Smtp => _container.GetMappedPublicPort(SmtpPort);

    /// <summary>Tìm email theo người nhận qua API của Mailpit; chờ tối đa ~2 giây.</summary>
    public async Task<System.Text.Json.JsonElement[]> FindByRecipientAsync(string to, int expected = 1)
    {
        using var api = Api();
        System.Text.Json.JsonElement[] found = [];
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var search = await System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<System.Text.Json.JsonElement>(
                api, $"api/v1/search?query={Uri.EscapeDataString("to:" + to)}");
            found = search.GetProperty("messages").EnumerateArray().ToArray();
            if (found.Length >= expected)
                return found;
            await Task.Delay(100);
        }

        return found;
    }

    public HttpClient Api() => new() { BaseAddress = new Uri($"http://{_container.Hostname}:{_container.GetMappedPublicPort(HttpPort)}/") };

    public Task InitializeAsync() => _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();
}

/// <summary>
/// BE-009 phần 1, đầu ra Ngày 8 "email gửi qua Mailpit": <see cref="MailKitSmtpMailer"/> gửi thật tới máy chủ SMTP Mailpit và đọc lại qua API
/// của Mailpit (FR-NTF-03, BR-11). Cần Docker như các test PostgreSQL.
/// </summary>
public class MailpitDeliveryTests(MailpitFixture mailpit) : IClassFixture<MailpitFixture>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly MailKitSmtpMailer Mailer = new(NullLogger<MailKitSmtpMailer>.Instance);

    [Fact]
    public async Task FR_NTF_03_BE_009_Send_DeliversToMailpit_WithVietnameseSubjectAndBody()
    {
        var to = $"doc.gia.{Guid.NewGuid():N}@example.com";
        const string subject = "Nhắc hạn trả sách: Lập trình C# căn bản";
        const string body = "Chào bạn,\nSách \"Lập trình C# căn bản\" đến hạn trả ngày 12/12/2026.\nThư viện LIBERO.";
        var settings = new SmtpSettings {
            Host = mailpit.Host, Port = mailpit.Smtp, SenderEmail = "no-reply@libero.local", SenderName = "Thư viện LIBERO", EnableSsl = false
        };

        await Mailer.SendAsync(settings, new EmailMessage(to, subject, body));

        using var api = mailpit.Api();
        var summary = await FindAsync(api, to);
        Assert.Equal(subject, summary.GetProperty("Subject").GetString());
        Assert.Equal("no-reply@libero.local", summary.GetProperty("From").GetProperty("Address").GetString());
        Assert.Equal("Thư viện LIBERO", summary.GetProperty("From").GetProperty("Name").GetString());

        var detail = await api.GetFromJsonAsync<JsonElement>($"api/v1/message/{summary.GetProperty("ID").GetString()}", Web);
        Assert.Equal(body, detail.GetProperty("Text").GetString()!.Replace("\r\n", "\n").TrimEnd('\n'));
    }

    [Fact]
    public async Task BE_009_Send_SslRequired_ButServerHasNoStartTls_FailsInsteadOfSendingPlaintext()
    {
        // Mailpit mặc định không hỗ trợ STARTTLS: bật SSL thì phải lỗi, không được lặng lẽ gửi bản rõ.
        var to = $"plaintext.{Guid.NewGuid():N}@example.com";
        var settings = new SmtpSettings {
            Host = mailpit.Host, Port = mailpit.Smtp, SenderEmail = "no-reply@libero.local", EnableSsl = true, TimeoutSeconds = 5
        };

        var ex = await Assert.ThrowsAsync<SmtpDeliveryException>(() => Mailer.SendAsync(settings, new EmailMessage(to, "Thử", "Không được gửi")));

        // Lỗi cấu hình (SSL bật nhưng máy chủ không có STARTTLS): thử lại cũng không ích gì cho tới khi Admin sửa (review PR-29 #1).
        Assert.True(ex.IsConfigurationError);
        using var api = mailpit.Api();
        var search = await api.GetFromJsonAsync<JsonElement>($"api/v1/search?query={Uri.EscapeDataString("to:" + to)}", Web);
        Assert.Equal(0, search.GetProperty("messages").GetArrayLength());
    }

    private static async Task<JsonElement> FindAsync(HttpClient api, string to)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var search = await api.GetFromJsonAsync<JsonElement>($"api/v1/search?query={Uri.EscapeDataString("to:" + to)}", Web);
            var messages = search.GetProperty("messages");
            if (messages.GetArrayLength() > 0)
                return messages[0];
            await Task.Delay(100);
        }

        throw new Xunit.Sdk.XunitException($"Mailpit không nhận được email gửi tới {to}.");
    }
}
