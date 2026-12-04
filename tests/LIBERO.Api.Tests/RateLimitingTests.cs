using LIBERO.Api.Tests.Infrastructure;
using Xunit;
using System.Net;
using System.Net.Http.Json;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;

namespace LIBERO.Api.Tests;

/// <summary>
/// Giới hạn tần suất cho endpoint công khai (BR-28/BR-31) và cấu hình forwarded headers sau reverse proxy.
/// TestServer không có IP kết nối thật, nên một startup filter đặt <c>RemoteIpAddress</c> từ header <c>X-Test-Remote</c>.
/// </summary>
public sealed class RateLimitingTests : IClassFixture<ApiFactory>
{
    private const string Limited = "/_test/limited";
    private static readonly System.Text.Json.JsonSerializerOptions Json = Configure();
    private readonly ApiFactory _factory;

    private static System.Text.Json.JsonSerializerOptions Configure()
    {
        var o = new System.Text.Json.JsonSerializerOptions();
        ApiJson.Apply(o);
        return o;
    }

    public RateLimitingTests(ApiFactory factory) => _factory = factory;

    private HttpClient Client(Dictionary<string, string?>? config = null)
        => _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(config ?? []));
            b.ConfigureServices(s => s.AddTransient<IStartupFilter, RemoteIpFilter>());
        }).CreateClient();

    private static HttpRequestMessage Get(string url, string remoteIp, params (string, string)[] headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-Test-Remote", remoteIp);
        foreach (var (k, v) in headers) request.Headers.Add(k, v);
        return request;
    }

    private static Dictionary<string, string?> Limit(int permit, int windowSeconds = 60) => new()
    {
        ["RateLimiting:PublicAuth:PermitLimit"] = permit.ToString(),
        ["RateLimiting:PublicAuth:WindowSeconds"] = windowSeconds.ToString()
    };

    [Fact]
    public async Task BR_28_RateLimit_WithinLimit_AllRequestsSucceed()
    {
        var client = Client(Limit(3));
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get(Limited, "10.0.0.1"))).StatusCode);
    }

    [Fact]
    public async Task BR_28_RateLimit_ExceedingLimit_Returns429ApiErrorWithRetryAfter()
    {
        var client = Client(Limit(2, 60));
        await client.SendAsync(Get(Limited, "10.0.0.2"));
        await client.SendAsync(Get(Limited, "10.0.0.2"));

        var response = await client.SendAsync(Get(Limited, "10.0.0.2"));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Json);
        Assert.NotNull(error);
        Assert.Equal(429, error!.Status);
        Assert.Equal(ApiMessages.TooManyRequests, error.Message);
        Assert.Null(error.Code); // không có mã lỗi riêng trong Contracts; client dựa vào HTTP 429

        Assert.True(response.Headers.TryGetValues("Retry-After", out var values));
        var seconds = int.Parse(values!.Single());
        Assert.InRange(seconds, 1, 60);
    }

    [Fact]
    public async Task BR_28_RateLimit_IsPerClientIp_OneClientDoesNotBlockAnother()
    {
        var client = Client(Limit(1));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get(Limited, "10.0.0.3"))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SendAsync(Get(Limited, "10.0.0.3"))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get(Limited, "10.0.0.4"))).StatusCode);
    }

    [Fact]
    public async Task BR_28_RateLimit_EndpointsWithoutPolicy_AreNotLimited()
    {
        var client = Client(Limit(1));
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get("/_test/anon", "10.0.0.5"))).StatusCode);
    }

    [Fact]
    public async Task BR_28_RateLimit_RejectedRequest_DoesNotReachAuthenticationHook()
    {
        // Request bị chặn phải dừng trước UseAuthentication: không tốn truy vấn DB của hook D-27 cho kẻ dò mật khẩu.
        var client = Client(Limit(1));
        await client.SendAsync(Get(Limited, "10.0.0.6"));
        var before = _factory.AccountStatus.Calls;

        var rejected = new HttpRequestMessage(HttpMethod.Get, Limited);
        rejected.Headers.Add("X-Test-Remote", "10.0.0.6");
        rejected.Headers.Authorization = new("Bearer", TestTokens.For(LIBERO.Contracts.Users.UserRole.Reader, userId: 99));
        var response = await client.SendAsync(rejected);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(before, _factory.AccountStatus.Calls);
    }

    [Fact]
    public async Task BR_28_RateLimit_WindowResets_AllowsAgainAfterWindow()
    {
        var client = Client(Limit(1, 1));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get(Limited, "10.0.0.7"))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SendAsync(Get(Limited, "10.0.0.7"))).StatusCode);

        await Task.Delay(TimeSpan.FromMilliseconds(1300));

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get(Limited, "10.0.0.7"))).StatusCode);
    }

    [Theory]
    [InlineData("0", "60")]
    [InlineData("5", "0")]
    public void BR_28_RateLimit_InvalidConfig_FailsAtStartup(string permit, string window)
    {
        var config = new Dictionary<string, string?>
        {
            ["RateLimiting:PublicAuth:PermitLimit"] = permit,
            ["RateLimiting:PublicAuth:WindowSeconds"] = window
        };
        var ex = Assert.ThrowsAny<Exception>(() => Client(config));
        Assert.Contains("PermitLimit", Flatten(ex));
    }

    private static string Flatten(Exception ex)
        => string.Join(" | ", Chain(ex).Select(e => e.Message));

    private static IEnumerable<Exception> Chain(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException) yield return ex;
    }

    // ---- Forwarded headers ----

    [Fact]
    public async Task ForwardedHeaders_DefaultOff_ClientCannotSpoofIpToEvadeLimit()
    {
        var client = Client(Limit(1));
        Assert.Equal(HttpStatusCode.OK,
            (await client.SendAsync(Get(Limited, "10.0.1.1", ("X-Forwarded-For", "1.1.1.1")))).StatusCode);

        // Đổi X-Forwarded-For không giúp né giới hạn khi tính năng tắt.
        var second = await client.SendAsync(Get(Limited, "10.0.1.1", ("X-Forwarded-For", "2.2.2.2")));
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    [Fact]
    public async Task ForwardedHeaders_TrustedProxy_UsesForwardedClientIp()
    {
        var config = Limit(1);
        config["ForwardedHeaders:Enabled"] = "true";
        config["ForwardedHeaders:KnownProxies:0"] = "10.0.2.1";
        var client = Client(config);

        var first = await client.SendAsync(Get(Limited, "10.0.2.1", ("X-Forwarded-For", "203.0.113.7"), ("X-Forwarded-Proto", "https")));
        var body = await first.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal("203.0.113.7", body!["ip"]);
        Assert.Equal("https", body["scheme"]);

        // Cùng proxy nhưng khách khác → bộ đếm riêng; khách cũ → bị chặn.
        Assert.Equal(HttpStatusCode.OK,
            (await client.SendAsync(Get(Limited, "10.0.2.1", ("X-Forwarded-For", "203.0.113.8")))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await client.SendAsync(Get(Limited, "10.0.2.1", ("X-Forwarded-For", "203.0.113.7")))).StatusCode);
    }

    [Fact]
    public async Task ForwardedHeaders_UntrustedSource_HeaderIgnored()
    {
        var config = Limit(1);
        config["ForwardedHeaders:Enabled"] = "true";
        config["ForwardedHeaders:KnownProxies:0"] = "10.0.3.1";
        var client = Client(config);

        // Nguồn 10.0.3.99 không phải proxy được tin: header giả mạo bị bỏ qua, vẫn tính theo IP kết nối.
        await client.SendAsync(Get(Limited, "10.0.3.99", ("X-Forwarded-For", "5.5.5.5")));
        var second = await client.SendAsync(Get(Limited, "10.0.3.99", ("X-Forwarded-For", "6.6.6.6")));

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    [Fact]
    public async Task ForwardedHeaders_TrustedNetwork_Cidr_IsHonored()
    {
        var config = Limit(5);
        config["ForwardedHeaders:Enabled"] = "true";
        config["ForwardedHeaders:KnownNetworks:0"] = "10.0.4.0/24";
        var client = Client(config);

        var response = await client.SendAsync(Get(Limited, "10.0.4.77", ("X-Forwarded-For", "198.51.100.9")));
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        Assert.Equal("198.51.100.9", body!["ip"]);
    }

    [Fact]
    public void ForwardedHeaders_InvalidProxyAddress_FailsAtStartup()
    {
        var config = new Dictionary<string, string?>
        {
            ["ForwardedHeaders:Enabled"] = "true",
            ["ForwardedHeaders:KnownProxies:0"] = "not-an-ip"
        };
        Assert.ThrowsAny<Exception>(() => Client(config));
    }

    private sealed class RemoteIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers.TryGetValue("X-Test-Remote", out var ip) && IPAddress.TryParse(ip, out var address))
                    context.Connection.RemoteIpAddress = address;
                return nextMiddleware();
            });
            next(app);
        };
    }
}
