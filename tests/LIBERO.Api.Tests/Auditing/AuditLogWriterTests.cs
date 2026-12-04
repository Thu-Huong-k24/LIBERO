using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LIBERO.Api.Tests.Auditing;

/// <summary>BE-006, BR-36: ghi Audit Log cùng giao dịch nghiệp vụ, đúng người thực hiện, không lộ secret, chỉ thêm.</summary>
[Collection(PostgresFixture.CollectionName)]
public class AuditLogWriterTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = null!;

    public async Task InitializeAsync() => _connectionString = await postgres.CreateMigratedDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private static AuditLogWriter Writer(LiberoDbContext db, TestHttp.Accessor accessor)
        => new(db, TestHttp.CurrentUser(accessor), accessor);

    // ---------- Ghi đúng ----------

    [Fact]
    public async Task BR_36_Add_FromAuthenticatedRequest_RecordsActorIpUserAgentAndDetails()
    {
        await using var db = NewDb();
        var admin = await Seed.AddUserAsync(db, UserRole.Admin);
        var writer = Writer(db, TestHttp.Request((int)admin.UserId, UserRole.Admin, "203.0.113.9", "LIBERO-WPF/1.0"));

        writer.Add(new AuditEntry(AuditActions.ConfigChanged, "SystemConfig", "MaxBooks",
            new { before = 5, after = 7, note = "Tăng hạn mức" }));
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var row = await read.AuditLogs.SingleAsync();
        Assert.Equal(admin.UserId, row.UserId);
        Assert.Equal("Đổi cấu hình", row.Action);
        Assert.Equal("SystemConfig", row.EntityType);
        Assert.Equal("MaxBooks", row.EntityId);
        Assert.Equal("203.0.113.9", row.IpAddress?.ToString());
        Assert.Equal("LIBERO-WPF/1.0", row.UserAgent);
        Assert.True(row.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        var json = await ScalarAsync("SELECT details::text FROM audit_logs");
        Assert.Contains("\"before\": 5", json);
        Assert.Contains("\"note\": \"Tăng hạn mức\"", json);
        Assert.Equal("jsonb", await ScalarAsync("SELECT pg_typeof(details)::text FROM audit_logs"));
    }

    [Fact]
    public async Task BR_36_Add_WithoutDetails_StoresEmptyJsonObject()
    {
        await using var db = NewDb();
        Writer(db, TestHttp.NoRequest()).Add(new AuditEntry(AuditActions.ReportExported));
        await db.SaveChangesAsync();

        Assert.Equal("{}", await ScalarAsync("SELECT details::text FROM audit_logs"));
    }

    [Fact]
    public async Task BR_36_Add_FromBackgroundJob_ActorIsSystemNull()
    {
        await using var db = NewDb();
        Writer(db, TestHttp.NoRequest()).Add(new AuditEntry(AuditActions.ReservationRejected, "Reservation", "RS-1001"));
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var row = await read.AuditLogs.SingleAsync();
        Assert.Null(row.UserId);
        Assert.Null(row.IpAddress);
        Assert.Null(row.UserAgent);
    }

    [Fact]
    public async Task BR_36_Add_AnonymousRequest_ActorNullButIpIsKept()
    {
        await using var db = NewDb();
        Writer(db, TestHttp.Request(userId: null, ip: "198.51.100.4")).Add(new AuditEntry(AuditActions.PasswordChangeFailed));
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var row = await read.AuditLogs.SingleAsync();
        Assert.Null(row.UserId);
        Assert.Equal("198.51.100.4", row.IpAddress?.ToString());
    }

    [Fact]
    public async Task BR_36_Add_ExplicitActor_OverridesRequestUser()
    {
        await using var db = NewDb();
        var locked = await Seed.AddUserAsync(db);
        var other = await Seed.AddUserAsync(db, UserRole.Admin);
        var writer = Writer(db, TestHttp.Request((int)other.UserId, UserRole.Admin));

        writer.Add(new AuditEntry(AuditActions.AccountLocked, "User", locked.UserCode, ActorUserId: (int)locked.UserId));
        await db.SaveChangesAsync();

        await using var read = NewDb();
        Assert.Equal(locked.UserId, (await read.AuditLogs.SingleAsync()).UserId);
    }

    [Fact]
    public async Task BR_36_Add_UserAgentLongerThanColumn_IsTruncatedNotRejected()
    {
        await using var db = NewDb();
        Writer(db, TestHttp.Request(userAgent: new string('x', 900))).Add(new AuditEntry(AuditActions.ReportExported));
        await db.SaveChangesAsync();

        await using var read = NewDb();
        Assert.Equal(500, (await read.AuditLogs.SingleAsync()).UserAgent!.Length);
    }

    // ---------- Cùng giao dịch ----------

    [Fact]
    public async Task BR_36_Add_RolledBackWithBusinessTransaction_LeavesNoAuditRow()
    {
        await using var db = NewDb();
        var admin = await Seed.AddUserAsync(db, UserRole.Admin);

        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Writer(db, TestHttp.Request((int)admin.UserId, UserRole.Admin))
                .Add(new AuditEntry(AuditActions.AccountLocked, "User", "X"));
            await db.SaveChangesAsync();
            await tx.RollbackAsync();
        }

        await using var read = NewDb();
        Assert.Empty(await read.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task BR_36_Add_IsNotPersistedUntilCallerSaves()
    {
        await using var db = NewDb();
        Writer(db, TestHttp.NoRequest()).Add(new AuditEntry(AuditActions.ReportExported));

        await using var read = NewDb();
        Assert.Empty(await read.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task BR_36_AuditRows_CannotBeUpdatedOrDeleted()
    {
        await using var db = NewDb();
        Writer(db, TestHttp.NoRequest()).Add(new AuditEntry(AuditActions.ReportExported));
        await db.SaveChangesAsync();

        // Trigger append-only của DB chặn cả tài khoản ứng dụng (BR-36), dịch vụ này không có đường nào sửa/xóa.
        await Assert.ThrowsAsync<PostgresException>(() => ExecAsync("UPDATE audit_logs SET action = 'Sửa'"));
        await Assert.ThrowsAsync<PostgresException>(() => ExecAsync("DELETE FROM audit_logs"));
    }

    // ---------- Không lộ secret ----------

    [Theory]
    [InlineData("password")]
    [InlineData("NewPassword")]
    [InlineData("smtpPassword")]
    [InlineData("otp")]
    [InlineData("OtpCode")]
    [InlineData("accessToken")]
    [InlineData("secret")]
    [InlineData("clientSecret")]
    [InlineData("passwordHash")]
    public void BR_36_Add_SensitiveKey_IsRejected(string key)
    {
        var writer = Writer(null!, TestHttp.NoRequest());
        var ex = Assert.Throws<ArgumentException>(() =>
            writer.Add(new AuditEntry("A", Details: new Dictionary<string, object?> { [key] = "x" })));
        Assert.Contains(key, ex.Message);
    }

    [Fact]
    public void BR_36_Add_SensitiveKeyNested_InObjectOrArray_IsRejected()
    {
        var writer = Writer(null!, TestHttp.NoRequest());
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", Details: new { before = new { smtpPassword = "x" } })));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", Details: new { items = new[] { new { token = "x" } } })));
    }

    [Fact]
    public async Task BR_36_Add_SensitiveWordInValueButNotKey_IsAllowed()
    {
        // Chỉ kiểm tên khóa: ghi chú tự do được phép nhắc từ "mật khẩu".
        await using var db = NewDb();
        Writer(db, TestHttp.NoRequest()).Add(new AuditEntry("A", Details: new { note = "Người dùng đổi mật khẩu", field = "SmtpPassword" }));
        await db.SaveChangesAsync();

        Assert.Contains("đổi mật khẩu", await ScalarAsync("SELECT details::text FROM audit_logs"));
    }

    // ---------- Dữ liệu vào sai ----------

    [Fact]
    public void BR_36_Add_InvalidEntries_AreRejected()
    {
        var writer = Writer(null!, TestHttp.NoRequest());
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("")));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("   ")));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry(new string('a', 101))));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", EntityType: new string('a', 101))));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", EntityId: new string('a', 101))));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", ActorUserId: 0)));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", Details: "chuỗi")));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", Details: new[] { 1, 2 })));
        Assert.Throws<ArgumentException>(() => writer.Add(new AuditEntry("A", Details: new { big = new string('x', 20_000) })));
    }

    [Fact]
    public async Task BR_36_Add_BoundaryLengths_AreAccepted()
    {
        // 100 ký tự là đúng giới hạn cột
        await using var db = NewDb();
        Writer(db, TestHttp.NoRequest()).Add(new AuditEntry(new string('a', 100), new string('b', 100), new string('c', 100)));
        await db.SaveChangesAsync();

        await using var read = NewDb();
        Assert.Equal(100, (await read.AuditLogs.SingleAsync()).Action.Length);
    }

    [Fact]
    public void BR_36_AuditActions_AreUniqueAndFitTheColumn()
    {
        var values = typeof(AuditActions).GetFields()
            .Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToList();
        Assert.Equal(values.Count, values.Distinct().Count());
        Assert.All(values, v => Assert.InRange(v.Length, 1, 100));
        // BR-36 liệt kê: khóa/mở khóa, đổi vai trò, đổi cấu hình, thu phạt, nhập kho, import/export.
        Assert.Contains("Khóa tài khoản", values);
        Assert.Contains("Mở khóa tài khoản", values);
        Assert.Contains("Đổi vai trò", values);
        Assert.Contains("Đổi cấu hình", values);
        Assert.Contains("Thu tiền phạt", values);
        Assert.Contains("Nhập thêm bản sao", values);
        Assert.Contains("Import sách", values);
        Assert.Contains("Xuất báo cáo", values);
    }

    // ---------- Tiện ích ----------

    private async Task<string> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, connection);
        return (string)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task ExecAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync();
    }
}
