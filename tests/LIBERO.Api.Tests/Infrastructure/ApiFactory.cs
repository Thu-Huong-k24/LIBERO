using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Host test của LIBERO.Api: cấp Jwt:Key giả (chỉ dùng cho test) và nạp các controller giả trong
/// <see cref="TestEndpointsController"/> để kích hoạt từng loại lỗi/vai trò. Không cần DB.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string TestKey = "test-only-signing-key-0123456789-abcdefghij-0123456789-abcdefghij-xyz";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = TestKey }));

        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly));
    }
}
