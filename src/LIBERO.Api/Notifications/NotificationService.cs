using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Notifications;

public sealed class NotificationService(LiberoDbContext db) : INotificationService
{
    public void Add(int userId, NotificationContent content)
    {
        if (userId <= 0)
            throw new ArgumentException("userId phải là số dương.", nameof(userId));
        content.Validate();
        db.Notifications.Add(ToEntity(userId, content));
    }

    public async Task<int> AddForRoleAsync(UserRole role, NotificationContent content, CancellationToken ct = default)
    {
        content.Validate();
        var userIds = await db.Users.AsNoTracking()
            .Where(u => u.Role == role && u.Status == UserStatus.Active)
            .OrderBy(u => u.UserId)
            .Select(u => u.UserId)
            .ToListAsync(ct);

        foreach (var id in userIds)
            db.Notifications.Add(ToEntity(id, content));
        return userIds.Count;
    }

    private static Notification ToEntity(long userId, NotificationContent c) => new()
    {
        UserId = userId,
        NotificationType = c.Type,
        Title = c.Title,
        Message = c.Message,
        TargetScreen = c.TargetScreen,
        TargetTab = c.TargetTab,
        TargetRefId = c.TargetRefId,
        IsImportant = c.IsImportant
    };
}
