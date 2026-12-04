using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Data;

public static class DatabaseExtensions
{
    public const string ConnectionStringName = "Default";

    /// <summary>
    /// Đăng ký <see cref="LiberoDbContext"/> với PostgreSQL. Chuỗi kết nối <c>ConnectionStrings:Default</c> lấy từ
    /// user-secrets/biến môi trường (không commit). Đọc lười: thiếu chuỗi kết nối chỉ báo lỗi khi thật sự dùng DB.
    /// Không bật <c>EnableRetryOnFailure</c> vì chiến lược thử lại không dùng được với transaction do mã gọi mở (BR-38).
    /// </summary>
    public static IServiceCollection AddLiberoDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddDbContext<LiberoDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    "Thiếu ConnectionStrings:Default. Đặt bằng user-secrets hoặc biến môi trường ConnectionStrings__Default (xem src/LIBERO.Api/README.md).");
            options.UseNpgsql(connectionString);
        });
        return services;
    }

    /// <summary>
    /// Theo <c>Database:Initialization</c>: <c>None</c> (mặc định) không làm gì; <c>Migrate</c> áp dụng migration chưa chạy.
    /// DB dev tạo từ <c>docker compose</c> đã có sẵn schema từ script SQL nên dùng <c>None</c>; <c>Migrate</c> dành cho DB trống.
    /// </summary>
    public static async Task InitializeLiberoDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<DatabaseOptions>>().Value;
        if (options.Initialization != DatabaseInitialization.Migrate)
            return;

        var db = scope.ServiceProvider.GetRequiredService<LiberoDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public DatabaseInitialization Initialization { get; set; } = DatabaseInitialization.None;
}

public enum DatabaseInitialization
{
    None,
    Migrate
}
