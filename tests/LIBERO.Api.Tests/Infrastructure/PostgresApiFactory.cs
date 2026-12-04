using LIBERO.Api.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Host test của <c>LIBERO.Api</c> nối PostgreSQL thật (BE-005): dùng <see cref="PostgresFixture.CreateMigratedDatabaseAsync"/>
/// để lấy chuỗi kết nối. Khác <see cref="ApiFactory"/> ở chỗ <b>không</b> thay <see cref="IAccountStatusReader"/>:
/// hook D-27 đọc <c>users.status</c> thật. Dùng cho test endpoint end-to-end, kiểm quyền theo chủ sở hữu và tranh chấp.
/// </summary>
public sealed class PostgresApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = ApiFactory.TestKey,
                ["ConnectionStrings:Default"] = connectionString,
                ["Database:Initialization"] = "None" // DB do fixture tạo sẵn
            }));

        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly));
    }
}
