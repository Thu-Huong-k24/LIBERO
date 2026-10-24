using LIBERO.Models;

namespace LIBERO.Services.Session;

/// <summary>
/// Ngữ cảnh người dùng hiện tại (vai trò, tên hiển thị). KHÔNG phải xác thực:
/// ở Giai đoạn 2 giá trị này chỉ do chức năng đổi vai trò demo đặt.
/// </summary>
public interface ISessionContext
{
    UserRole CurrentRole { get; }

    string DisplayName { get; }

    /// <summary>Hai chữ cái đầu cho avatar (chữ cái cuối + chữ cái đầu của họ tên, theo prototype).</summary>
    string Initials { get; }

    string RoleDisplayName { get; }

    event EventHandler? SessionChanged;

    void SwitchRole(UserRole role);
}
