using LIBERO.Api.Security;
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
public sealed class PostgresApiFactory(string connectionString, IReadOnlyDictionary<string, string?>? extraConfiguration = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = ApiFactory.TestKey,
                ["DataEncryption:Key"] = ApiFactory.TestEncryptionKey,
                // Worker gửi email nền tắt trong test; test tự gọi EmailOutboxDispatcher khi cần.
                ["EmailOutbox:Enabled"] = "false",
                ["ConnectionStrings:Default"] = connectionString,
                ["Database:Initialization"] = "None", // DB do fixture tạo sẵn
                ["Jobs:Enabled"] = "false",
                // Biến môi trường của máy dev không được làm test tạo Admin ngoài ý muốn; test bootstrap tự đặt lại hai khóa này.
                ["LIBERO_BOOTSTRAP_ADMIN_EMAIL"] = "",
                ["LIBERO_BOOTSTRAP_ADMIN_PASSWORD"] = ""
            });

            // Cấu hình thêm của từng test (ví dụ biến bootstrap Admin) phủ lên trên.
            if (extraConfiguration is not null)
                config.AddInMemoryCollection(extraConfiguration);
        });

        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly));
    }
}
