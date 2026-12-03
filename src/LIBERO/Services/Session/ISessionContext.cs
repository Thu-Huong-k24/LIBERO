using LIBERO.Models;
using LIBERO.Services.Auth;

namespace LIBERO.Services.Session;

/// <summary>
/// Phiên đăng nhập hiện tại: ai đang đăng nhập và vai trò của họ. Vai trò do tài khoản đã xác thực quyết định
/// (<see cref="SignIn"/>); chưa đăng nhập thì <see cref="IsSignedIn"/> = false và không có người dùng.
/// </summary>
public interface ISessionContext
{
    /// <summary>Vai trò của người dùng đang đăng nhập; khi chưa đăng nhập là Độc giả (quyền thấp nhất), không dùng để cấp quyền.</summary>
    UserRole CurrentRole { get; }

    bool IsSignedIn { get; }

    /// <summary>Mã người dùng hiện tại (dùng để lấy dữ liệu của chính họ: phiếu mượn, đơn đặt giữ...). Rỗng khi chưa đăng nhập.</summary>
    string UserId { get; }

    string DisplayName { get; }

    /// <summary>Hai chữ cái đầu cho avatar (chữ cái cuối + chữ cái đầu của họ tên, theo prototype).</summary>
    string Initials { get; }

    string RoleDisplayName { get; }

    event EventHandler? SessionChanged;

    /// <summary>Bắt đầu phiên cho người dùng đã xác thực (thay thế hoàn toàn phiên cũ).</summary>
    void SignIn(AuthenticatedUser user);

    /// <summary>Kết thúc phiên: xóa người dùng và vai trò hiện tại.</summary>
    void SignOut();
}
