using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using LIBERO.Api.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Host test của LIBERO.Api: cấp Jwt:Key giả (chỉ dùng cho test) và nạp các controller giả trong
/// <see cref="TestEndpointsController"/> để kích hoạt từng loại lỗi/vai trò. Không cần DB: hook D-27 dùng
/// <see cref="FakeAccountStatusReader"/> (mặc định mọi tài khoản Active), lấy ra qua <see cref="AccountStatus"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeAccountStatusReader AccountStatus { get; } = new();

    public const string TestKey = "test-only-signing-key-0123456789-abcdefghij-0123456789-abcdefghij-xyz";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = TestKey,
                ["Jobs:Enabled"] = "false",
                // Host này không có DB: biến bootstrap Admin trên máy dev không được làm khởi động chạm DB.
                ["LIBERO_BOOTSTRAP_ADMIN_EMAIL"] = "",
                ["LIBERO_BOOTSTRAP_ADMIN_PASSWORD"] = ""
            }));

        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);
            services.RemoveAll<IAccountStatusReader>();
            services.AddSingleton<IAccountStatusReader>(sp =>
            {
                AccountStatus.Attach(sp.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>());
                return AccountStatus;
            });
        });
    }
}
