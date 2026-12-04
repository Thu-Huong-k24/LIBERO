using LIBERO.Api.Data;
using LIBERO.Api.Notifications;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>BE-008, BR-25: tạo thông báo trong ứng dụng, cùng giao dịch nghiệp vụ, target hợp lệ theo NotificationTargets (D-17).</summary>
[Collection(PostgresFixture.CollectionName)]
public class NotificationServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = null!;

    public async Task InitializeAsync() => _connectionString = await postgres.CreateMigratedDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private static NotificationContent Sample(string? screen = null, string? tab = null, string? refId = null) =>
        new(NotificationType.Warning, "Đơn giữ sắp hết hạn", "Đơn RS-1031 sẽ hết hạn sau 12 giờ.", screen, tab, refId);

    // ---------- Add ----------

    [Fact]
    public async Task BR_25_Add_StoresAllFields_UnreadByDefault()
    {
        await using var db = NewDb();
        var reader = await Seed.AddUserAsync(db);
        var content = new NotificationContent(NotificationType.Error, "Quá hạn", "Phiếu TX-2401 đã quá hạn.",
            NotificationTargets.Loans, NotificationTargets.LoansActive, "TX-2401", IsImportant: true);

        new NotificationService(db).Add((int)reader.UserId, content);
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var row = await read.Notifications.SingleAsync();
        Assert.Equal(reader.UserId, row.UserId);
        Assert.Equal(NotificationType.Error, row.NotificationType);
        Assert.Equal("Quá hạn", row.Title);
        Assert.Equal("Phiếu TX-2401 đã quá hạn.", row.Message);
        Assert.Equal("loans", row.TargetScreen);
        Assert.Equal("active", row.TargetTab);
        Assert.Equal("TX-2401", row.TargetRefId);
        Assert.True(row.IsImportant);
        Assert.False(row.IsRead);
        Assert.Null(row.ReadAt);
        Assert.True(row.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task BR_25_Add_WithoutTarget_StoresNullTargets()
    {
        await using var db = NewDb();
        var reader = await Seed.AddUserAsync(db);
        new NotificationService(db).Add((int)reader.UserId, Sample());
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var row = await read.Notifications.SingleAsync();
        Assert.Null(row.TargetScreen);
        Assert.Null(row.TargetTab);
        Assert.Null(row.TargetRefId);
        Assert.False(row.IsImportant);
    }

    [Fact]
    public async Task BR_25_Add_RolledBackWithBusinessTransaction_LeavesNothing()
    {
        await using var db = NewDb();
        var reader = await Seed.AddUserAsync(db);
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            new NotificationService(db).Add((int)reader.UserId, Sample());
            await db.SaveChangesAsync();
            await tx.RollbackAsync();
        }

        await using var read = NewDb();
        Assert.Empty(await read.Notifications.ToListAsync());
    }

    [Fact]
    public async Task BR_25_Add_UnknownUser_FailsOnForeignKeyWhenSaved()
    {
        await using var db = NewDb();
        new NotificationService(db).Add(999_999, Sample());
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ---------- AddForRole ----------

    [Fact]
    public async Task BR_28_AddForRole_NotifiesActiveAccountsOfThatRoleOnly()
    {
        await using var db = NewDb();
        var admin1 = await Seed.AddUserAsync(db, UserRole.Admin);
        var admin2 = await Seed.AddUserAsync(db, UserRole.Admin);
        var lockedAdmin = Seed.NewUser(UserRole.Admin);
        lockedAdmin.Status = UserStatus.Locked;
        lockedAdmin.LockReason = "Đăng nhập sai 5 lần";
        lockedAdmin.LockedAt = DateTimeOffset.UtcNow;
        db.Users.Add(lockedAdmin);
        var librarian = await Seed.AddUserAsync(db, UserRole.Librarian);
        var reader = await Seed.AddUserAsync(db);
        await db.SaveChangesAsync();

        var count = await new NotificationService(db).AddForRoleAsync(UserRole.Admin,
            new NotificationContent(NotificationType.Error, "Tài khoản bị khóa", "Tài khoản 22520201 bị khóa do đăng nhập sai 5 lần.",
                NotificationTargets.Users, TargetRefId: "22520201", IsImportant: true));
        await db.SaveChangesAsync();

        Assert.Equal(2, count);
        await using var read = NewDb();
        var recipients = await read.Notifications.Select(n => n.UserId).OrderBy(x => x).ToListAsync();
        Assert.Equal(new[] { admin1.UserId, admin2.UserId }.OrderBy(x => x), recipients);
        Assert.DoesNotContain(lockedAdmin.UserId, recipients);
        Assert.DoesNotContain(librarian.UserId, recipients);
        Assert.DoesNotContain(reader.UserId, recipients);
    }

    [Fact]
    public async Task BR_28_AddForRole_NoAccountOfRole_ReturnsZeroAndAddsNothing()
    {
        await using var db = NewDb();
        await Seed.AddUserAsync(db);

        var count = await new NotificationService(db).AddForRoleAsync(UserRole.Admin, Sample());
        await db.SaveChangesAsync();

        Assert.Equal(0, count);
        await using var read = NewDb();
        Assert.Empty(await read.Notifications.ToListAsync());
    }

    // ---------- Kiểm tra nội dung ----------

    [Theory]
    [InlineData(NotificationTargets.Dashboard, null)]
    [InlineData(NotificationTargets.BookDetail, null)]
    [InlineData(NotificationTargets.Reservations, null)]
    [InlineData(NotificationTargets.Loans, NotificationTargets.LoansActive)]
    [InlineData(NotificationTargets.Loans, NotificationTargets.LoansHistory)]
    [InlineData(NotificationTargets.Loans, NotificationTargets.LoansFines)]
    [InlineData(NotificationTargets.Desk, NotificationTargets.DeskBorrow)]
    [InlineData(NotificationTargets.Desk, NotificationTargets.DeskReturn)]
    [InlineData(NotificationTargets.Desk, NotificationTargets.DeskReservations)]
    [InlineData(NotificationTargets.Books, null)]
    [InlineData(NotificationTargets.Users, null)]
    [InlineData(NotificationTargets.Reports, null)]
    [InlineData(NotificationTargets.Config, NotificationTargets.ConfigBusiness)]
    [InlineData(NotificationTargets.Config, NotificationTargets.ConfigSmtp)]
    [InlineData(NotificationTargets.Config, NotificationTargets.ConfigAudit)]
    public void BR_25_ValidTargets_AreAccepted(string screen, string? tab)
    {
        using var db = NewDb(); // chỉ thêm vào change tracker, không lưu
        new NotificationService(db).Add(1, Sample(screen, tab, "X-1"));
        Assert.Single(db.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("khong-co-man-hinh", null)]
    [InlineData(NotificationTargets.Loans, "business")]       // tab của màn khác
    [InlineData(NotificationTargets.Dashboard, "active")]     // màn không có tab
    [InlineData(NotificationTargets.Desk, "active")]
    public void BR_25_InvalidTargets_AreRejected(string screen, string? tab)
        => Assert.Throws<ArgumentException>(() => new NotificationService(null!).Add(1, Sample(screen, tab)));

    [Fact]
    public void BR_25_TabOrRefWithoutScreen_IsRejected()
    {
        var service = new NotificationService(null!);
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample(screen: null, tab: "active")));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample(screen: null, refId: "TX-1")));
    }

    [Fact]
    public void BR_25_InvalidContent_IsRejected()
    {
        var service = new NotificationService(null!);
        Assert.Throws<ArgumentException>(() => service.Add(0, Sample()));
        Assert.Throws<ArgumentException>(() => service.Add(-1, Sample()));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample() with { Title = "" }));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample() with { Title = new string('t', 151) }));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample() with { Message = " " }));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample() with { Message = new string('m', 501) }));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample(NotificationTargets.Loans, refId: new string('r', 51))));
        Assert.Throws<ArgumentException>(() => service.Add(1, Sample() with { Type = (NotificationType)99 }));
    }

    [Fact]
    public void BR_25_BoundaryLengths_AreAccepted()
    {
        using var db = NewDb();
        new NotificationService(db).Add(1, Sample() with { Title = new string('t', 150), Message = new string('m', 500) });
        Assert.Single(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task BR_25_AddForRole_InvalidContent_IsRejectedBeforeQuerying()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new NotificationService(null!).AddForRoleAsync(UserRole.Admin, Sample() with { Title = "" }));
    }
}
