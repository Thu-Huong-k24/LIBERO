using Npgsql;
using Xunit;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Hạ tầng test: tạo DB riêng cho mỗi test không được phụ thuộc việc có phiên nào đang ở <c>template1</c>.
/// Lỗi gốc (chạy full suite): <c>55006: source database "template1" is being accessed by other users</c>,
/// làm <c>CreateLoansEndpointsTests.InitializeAsync</c> fail ngẫu nhiên dù không có lỗi nghiệp vụ.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class PostgresFixtureTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Infra_CreateEmptyDatabase_Succeeds_WhileAnotherSessionIsConnectedToTemplate1()
    {
        var anyDb = await postgres.CreateEmptyDatabaseAsync();
        var template1 = new NpgsqlConnectionStringBuilder(anyDb) { Database = "template1", Pooling = false }.ConnectionString;

        // Giữ một phiên trong template1, giống autovacuum hay một test khác đang ở đó đúng lúc CREATE DATABASE chạy.
        await using var holder = new NpgsqlConnection(template1);
        await holder.OpenAsync();

        var connectionString = await postgres.CreateEmptyDatabaseAsync();

        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT 1", db);
        Assert.Equal(1, await cmd.ExecuteScalarAsync());
    }
}
