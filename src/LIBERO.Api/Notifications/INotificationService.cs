using LIBERO.Contracts.Users;

namespace LIBERO.Api.Notifications;

/// <summary>
/// Tạo thông báo trong ứng dụng (BR-25). Thông báo được thêm vào <b>cùng <c>DbContext</c></b> với giao dịch nghiệp vụ và chỉ lưu khi người gọi
/// <c>SaveChanges</c> trong giao dịch đó, nên nghiệp vụ rollback thì thông báo cũng không còn. Đọc/đánh dấu đã đọc là việc của
/// endpoint thông báo (story riêng), không thuộc dịch vụ này.
/// </summary>
public interface INotificationService
{
    /// <summary>Thông báo cho một người dùng.</summary>
    /// <exception cref="ArgumentException"><paramref name="userId"/> không dương hoặc <paramref name="content"/> sai.</exception>
    void Add(int userId, NotificationContent content);

    /// <summary>
    /// Thông báo cho mọi tài khoản <b>đang hoạt động</b> của một vai trò (ví dụ báo Admin khi tài khoản bị khóa do đăng nhập sai, BR-28).
    /// Tài khoản bị khóa không nhận. Trả về số người được thông báo.
    /// </summary>
    Task<int> AddForRoleAsync(UserRole role, NotificationContent content, CancellationToken ct = default);
}
