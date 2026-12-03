using LIBERO.Models;
using LIBERO.Services.Auth;

namespace LIBERO.Services.Session;

/// <summary>
/// Phiên đăng nhập của bản demo (bộ nhớ). Khởi đầu và sau khi đăng xuất là "chưa đăng nhập": không có người dùng,
/// không giữ lại mã/tên/vai trò của phiên trước.
/// </summary>
public sealed class DemoSessionContext : ISessionContext
{
    private AuthenticatedUser? _user;

    public DemoSessionContext()
    {
        SyncSeed();
    }

    public bool IsSignedIn => _user != null;

    public UserRole CurrentRole => _user?.Role ?? UserRole.Reader;

    public string UserId => _user?.Id ?? string.Empty;

    public string DisplayName => _user?.FullName ?? string.Empty;

    public string Initials
    {
        get
        {
            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? "?" : string.Concat(parts[^1][0], parts[0][0]);
        }
    }

    public string RoleDisplayName => _user == null
        ? string.Empty
        : CurrentRole switch
        {
            UserRole.Reader => "Độc giả",
            UserRole.Librarian => "Thủ thư",
            UserRole.Admin => "Quản trị viên",
            _ => string.Empty
        };

    public event EventHandler? SessionChanged;

    public void SignIn(AuthenticatedUser user)
    {
        _user = user ?? throw new ArgumentNullException(nameof(user));
        SyncSeed();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SignOut()
    {
        _user = null;
        SyncSeed();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Báo cho kho dữ liệu mẫu biết ai đang thao tác để Audit Log ghi đúng người thực hiện (BR-36).</summary>
    private void SyncSeed()
    {
        LIBERO.Data.Mock.MockDataSeed.CurrentUserId = UserId;
        LIBERO.Data.Mock.MockDataSeed.CurrentUserName = DisplayName;
    }
}
