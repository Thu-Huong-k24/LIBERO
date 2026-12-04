using LIBERO.Api.Data;
using LIBERO.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Data;

/// <summary>BE-002: đăng ký <see cref="LiberoDbContext"/> và cờ <c>Database:Initialization</c>.</summary>
[Collection(PostgresFixture.CollectionName)]
public class DatabaseInitializationTests(PostgresFixture postgres)
{
    private static ServiceProvider BuildServices(string? connectionString, string? initialization)
    {
        var settings = new Dictionary<string, string?>();
        if (connectionString is not null) settings["ConnectionStrings:Default"] = connectionString;
        if (initialization is not null) settings["Database:Initialization"] = initialization;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection().AddLiberoDatabase(configuration).BuildServiceProvider();
    }

    [Fact]
    public async Task BE_002_Initialization_Migrate_AppliesMigrationsToEmptyDatabase()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync();
        await using var services = BuildServices(connectionString, "Migrate");

        await services.InitializeLiberoDatabaseAsync();

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LiberoDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await db.Users.CountAsync()); // bảng đã tồn tại và truy vấn được
    }

    [Theory]
    [InlineData(null)]
    [InlineData("None")]
    public async Task BE_002_Initialization_NoneOrUnset_LeavesDatabaseUntouched(string? setting)
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync();
        await using var services = BuildServices(connectionString, setting);

        await services.InitializeLiberoDatabaseAsync();

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LiberoDbContext>();
        Assert.Equal(db.Database.GetMigrations().Count(), (await db.Database.GetPendingMigrationsAsync()).Count()); // chưa áp dụng gì
    }

    [Fact]
    public async Task BE_002_Initialization_WithoutConnectionString_DoesNotFailUntilTheDatabaseIsUsed()
    {
        // Khởi động ứng dụng khi chưa cấu hình DB (CI, test không cần DB) không được lỗi; chỉ lỗi khi dùng DB.
        await using var services = BuildServices(connectionString: null, initialization: null);
        await services.InitializeLiberoDatabaseAsync();

        await using var scope = services.CreateAsyncScope();
        var ex = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<LiberoDbContext>());
        Assert.Contains("ConnectionStrings:Default", ex.Message);
    }

    [Fact]
    public async Task BE_002_Initialization_MigrateWithoutConnectionString_FailsWithClearMessage()
    {
        await using var services = BuildServices(connectionString: null, initialization: "Migrate");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => services.InitializeLiberoDatabaseAsync());

        Assert.Contains("ConnectionStrings:Default", ex.Message);
    }
}
