using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>
/// BE-111: kiểm thử tích hợp trên PostgreSQL thật cho <c>/api/notifications</c> (#46, #47, #48 — UC-17, FR-NTF-01/02, D-17, D-27).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class NotificationEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerAId;
    private int _readerBId;
    private int _librarianId;
    private int _lockedReaderId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var readerA = Seed.NewUser(UserRole.Reader);
        var readerB = Seed.NewUser(UserRole.Reader);
        var librarian = Seed.NewUser(UserRole.Librarian);
        var locked = Seed.NewUser(UserRole.Reader);
        locked.Status = UserStatus.Locked;
        locked.LockReason = "Khóa kiểm thử BE-111";
        locked.LockedAt = DateTimeOffset.UtcNow;

        db.Users.AddRange(readerA, readerB, librarian, locked);
        await db.SaveChangesAsync();

        _readerAId = IdConversion.ToContract(readerA.UserId);
        _readerBId = IdConversion.ToContract(readerB.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _lockedReaderId = IdConversion.ToContract(locked.UserId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task BE_111_AuthAndValidation_UnauthorizedLockedAndBadPaging_ReturnExpectedErrors()
    {
        var anon = _factory.CreateClient().Anonymous();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PutAsync("/api/notifications/1/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PutAsync("/api/notifications/read-all", null)).StatusCode);

        var lockedClient = _factory.CreateClient().AsRole(UserRole.Reader, _lockedReaderId);
        var lockedGet = await lockedClient.GetAsync("/api/notifications");
        Assert.Equal(HttpStatusCode.Forbidden, lockedGet.StatusCode);
        var lockedErr = await lockedGet.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, lockedErr?.Code);

        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerAId);
        var badPage = await readerClient.GetAsync("/api/notifications?page=0");
        Assert.Equal(HttpStatusCode.BadRequest, badPage.StatusCode);
        var badPageErr = await badPage.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, badPageErr?.Code);
        Assert.True(badPageErr!.FieldErrors!.ContainsKey(nameof(NotificationQuery.Page)));

        var badSize = await readerClient.GetAsync("/api/notifications?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, badSize.StatusCode);
        var badSizeErr = await badSize.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.True(badSizeErr!.FieldErrors!.ContainsKey(nameof(NotificationQuery.PageSize)));
    }

    [Fact]
    public async Task BE_111_GetMine_ReturnsNewestFirst_IsolatesUsers_FiltersUnread_AndKeepsTotalUnreadCount()
    {
        var baseTime = new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);
        int a1, a2, a3, b1;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var n1 = NewNotification(_readerAId, NotificationType.Info, "Cũ nhất đã đọc", "Nội dung 1", isRead: true, baseTime);
            var n2 = NewNotification(_readerAId, NotificationType.Warning, "Sắp đến hạn", "Nội dung 2", isRead: false, baseTime.AddMinutes(10),
                NotificationTargets.Loans, NotificationTargets.LoansActive, "TX-1001");
            var n3 = NewNotification(_readerAId, NotificationType.Error, "Quá hạn trả", "Nội dung 3", isRead: false, baseTime.AddMinutes(20),
                NotificationTargets.Loans, NotificationTargets.LoansFines, "TX-1002", isImportant: true);
            var nb = NewNotification(_readerBId, NotificationType.Success, "Của độc giả B", "Không được lộ", isRead: false, baseTime.AddMinutes(30));
            var nLib = NewNotification(_librarianId, NotificationType.Warning, "Đơn đặt giữ mới", "Dành cho thủ thư", isRead: false, baseTime.AddMinutes(40),
                NotificationTargets.Desk, NotificationTargets.DeskReservations, "RS-2001");

            db.Notifications.AddRange(n1, n2, n3, nb, nLib);
            await db.SaveChangesAsync();

            a1 = IdConversion.ToContract(n1.NotificationId);
            a2 = IdConversion.ToContract(n2.NotificationId);
            a3 = IdConversion.ToContract(n3.NotificationId);
            b1 = IdConversion.ToContract(nb.NotificationId);
        }

        var clientA = _factory.CreateClient().AsRole(UserRole.Reader, _readerAId);

        // Trang 1 (pageSize=2): trả 2 thông báo mới nhất của A (a3, a2), không chứa thông báo của B hay Thủ thư.
        var page1 = await clientA.GetFromJsonAsync<NotificationListDto>("/api/notifications?page=1&pageSize=2", Web);
        Assert.NotNull(page1);
        Assert.Equal(2, page1!.UnreadCount);
        Assert.Equal(3, page1.Notifications.TotalCount);
        Assert.Equal([a3, a2], page1.Notifications.Items.Select(x => x.NotificationId).ToArray());
        Assert.Equal(NotificationType.Error, page1.Notifications.Items[0].Type);
        Assert.Equal(NotificationTargets.Loans, page1.Notifications.Items[0].TargetScreen);
        Assert.Equal(NotificationTargets.LoansFines, page1.Notifications.Items[0].TargetTab);
        Assert.Equal("TX-1002", page1.Notifications.Items[0].TargetRefId);
        Assert.DoesNotContain(page1.Notifications.Items, x => x.NotificationId == b1);

        // Trang 2: còn lại thông báo cũ nhất a1, UnreadCount vẫn = 2.
        var page2 = await clientA.GetFromJsonAsync<NotificationListDto>("/api/notifications?page=2&pageSize=2", Web);
        Assert.Equal(2, page2!.UnreadCount);
        Assert.Equal([a1], page2.Notifications.Items.Select(x => x.NotificationId).ToArray());

        // Trang vượt quá tổng: trả rỗng, vẫn giữ đúng TotalCount và UnreadCount.
        var pageEmpty = await clientA.GetFromJsonAsync<NotificationListDto>("/api/notifications?page=5&pageSize=2", Web);
        Assert.Empty(pageEmpty!.Notifications.Items);
        Assert.Equal(3, pageEmpty.Notifications.TotalCount);
        Assert.Equal(2, pageEmpty.UnreadCount);

        // Lọc UnreadOnly=true: chỉ trả chưa đọc (a3, a2), tổng chưa đọc = 2.
        var unreadOnly = await clientA.GetFromJsonAsync<NotificationListDto>("/api/notifications?unreadOnly=true&page=1&pageSize=1", Web);
        Assert.Equal(2, unreadOnly!.Notifications.TotalCount);
        Assert.Equal(2, unreadOnly.UnreadCount);
        Assert.Equal([a3], unreadOnly.Notifications.Items.Select(x => x.NotificationId).ToArray());
        Assert.False(unreadOnly.Notifications.Items[0].IsRead);

        // Thủ thư cũng gọi được cùng endpoint (quyền All) và chỉ thấy thông báo của mình.
        var clientLib = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var libList = await clientLib.GetFromJsonAsync<NotificationListDto>("/api/notifications", Web);
        Assert.Single(libList!.Notifications.Items);
        Assert.Equal(NotificationTargets.DeskReservations, libList.Notifications.Items[0].TargetTab);
    }

    [Fact]
    public async Task BE_111_MarkAsRead_UpdatesOwnedNotificationIdempotently_AndReturns404ForMissingOrOthers()
    {
        var now = DateTimeOffset.UtcNow;
        int a1, b1;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var na = NewNotification(_readerAId, NotificationType.Info, "Thông báo A", "Nội dung A", isRead: false, now);
            var nb = NewNotification(_readerBId, NotificationType.Info, "Thông báo B", "Nội dung B", isRead: false, now);
            db.Notifications.AddRange(na, nb);
            await db.SaveChangesAsync();
            a1 = IdConversion.ToContract(na.NotificationId);
            b1 = IdConversion.ToContract(nb.NotificationId);
        }

        var clientA = _factory.CreateClient().AsRole(UserRole.Reader, _readerAId);

        // Đánh dấu của chính mình → 200, ReadAt được ghi, UnreadCount giảm về 0.
        var first = await clientA.PutAsync($"/api/notifications/{a1}/read", null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Gọi lặp lại → vẫn 200 (idempotent).
        var second = await clientA.PutAsync($"/api/notifications/{a1}/read", null);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        // Truy cập chéo thông báo của B hoặc id không tồn tại → 404.
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.PutAsync($"/api/notifications/{b1}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.PutAsync("/api/notifications/999999/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.PutAsync("/api/notifications/0/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.PutAsync("/api/notifications/-1/read", null)).StatusCode);

        await using var dbCheck = PostgresFixture.NewContext(_connectionString);
        var dbA = await dbCheck.Notifications.AsNoTracking().SingleAsync(n => n.NotificationId == IdConversion.ToDb(a1));
        var dbB = await dbCheck.Notifications.AsNoTracking().SingleAsync(n => n.NotificationId == IdConversion.ToDb(b1));
        Assert.True(dbA.IsRead);
        Assert.NotNull(dbA.ReadAt);
        Assert.False(dbB.IsRead);
        Assert.Null(dbB.ReadAt);
    }

    [Fact]
    public async Task BE_111_MarkAllAsRead_MarksOnlyCurrentUsersUnreadNotifications_AndIsIdempotent()
    {
        var now = DateTimeOffset.UtcNow;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            db.Notifications.AddRange(
                NewNotification(_readerAId, NotificationType.Info, "A1", "Msg 1", isRead: false, now),
                NewNotification(_readerAId, NotificationType.Warning, "A2", "Msg 2", isRead: false, now.AddMinutes(1)),
                NewNotification(_readerBId, NotificationType.Info, "B1", "Msg B", isRead: false, now.AddMinutes(2)));
            await db.SaveChangesAsync();
        }

        var clientA = _factory.CreateClient().AsRole(UserRole.Reader, _readerAId);
        Assert.Equal(HttpStatusCode.OK, (await clientA.PutAsync("/api/notifications/read-all", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientA.PutAsync("/api/notifications/read-all", null)).StatusCode);

        var listA = await clientA.GetFromJsonAsync<NotificationListDto>("/api/notifications", Web);
        Assert.Equal(0, listA!.UnreadCount);
        Assert.All(listA.Notifications.Items, item => Assert.True(item.IsRead));

        var listB = await _factory.CreateClient().AsRole(UserRole.Reader, _readerBId)
            .GetFromJsonAsync<NotificationListDto>("/api/notifications", Web);
        Assert.Equal(1, listB!.UnreadCount);
        Assert.False(listB.Notifications.Items[0].IsRead);
    }

    private static Notification NewNotification(
        int userId,
        NotificationType type,
        string title,
        string message,
        bool isRead,
        DateTimeOffset createdAt,
        string? targetScreen = null,
        string? targetTab = null,
        string? targetRefId = null,
        bool isImportant = false) => new()
    {
        UserId = IdConversion.ToDb(userId),
        NotificationType = type,
        Title = title,
        Message = message,
        TargetScreen = targetScreen,
        TargetTab = targetTab,
        TargetRefId = targetRefId,
        IsImportant = isImportant,
        IsRead = isRead,
        ReadAt = isRead ? createdAt.AddMinutes(1) : null,
        CreatedAt = createdAt
    };
}

