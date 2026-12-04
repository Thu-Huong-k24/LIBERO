using Xunit;
using LIBERO.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// PostgreSQL thật trong container (cần Docker). CLAUDE.md §3: test có khóa/transaction không được mock DbContext,
/// vì mock không tái hiện được <c>SELECT … FOR UPDATE</c>. Một container cho cả bộ test; mỗi nhóm test tạo DB riêng.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string CollectionName = "postgres";

    // Cùng phiên bản với docker-compose.yml (môi trường dev).
    // max_connections tăng vì mỗi test có DB riêng và mỗi DB có pool Npgsql riêng: bộ test lớn dần sẽ chạm trần mặc định 100
    // ("53300: too many clients already"), làm hỏng cả những test không liên quan.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithCommand("-c", "max_connections=400")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Tạo DB trống mới và trả chuỗi kết nối tới nó.</summary>
    public async Task<string> CreateEmptyDatabaseAsync()
    {
        var name = "libero_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await admin.OpenAsync();
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await cmd.ExecuteNonQueryAsync();
        }

        // Pool nhỏ và nhả nhanh: DB của test chỉ sống ngắn, không để mỗi DB giữ hàng chục kết nối nhàn rỗi.
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = name,
            MaxPoolSize = 12,
            ConnectionIdleLifetime = 2,
            ConnectionPruningInterval = 1
        }.ConnectionString;
    }

    /// <summary>DB mới có schema do migration EF tạo.</summary>
    public async Task<string> CreateMigratedDatabaseAsync()
    {
        var connectionString = await CreateEmptyDatabaseAsync();
        await using var db = NewContext(connectionString);
        await db.Database.MigrateAsync();
        return connectionString;
    }

    /// <summary>DB mới có schema do script SQL chuẩn (<c>database/scripts/0001_init_schema.sql</c>) tạo.</summary>
    public async Task<string> CreateScriptDatabaseAsync()
    {
        var connectionString = await CreateEmptyDatabaseAsync();
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "Schema", "0001_init_schema.sql");
        var script = await File.ReadAllTextAsync(scriptPath);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand(script, connection);
        await cmd.ExecuteNonQueryAsync();
        return connectionString;
    }

    public static LiberoDbContext NewContext(string connectionString) =>
        new(new DbContextOptionsBuilder<LiberoDbContext>().UseNpgsql(connectionString).Options);
}

[CollectionDefinition(PostgresFixture.CollectionName)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
