using LIBERO.Models;

namespace LIBERO.Services.Session;

/// <summary>Ngữ cảnh demo với 3 người dùng mẫu từ prototype. Mặc định là Độc giả.</summary>
public sealed class DemoSessionContext : ISessionContext
{
    private static readonly Dictionary<UserRole, string> Names = new()
    {
        [UserRole.Reader] = "Lê Minh Anh",
        [UserRole.Librarian] = "Nguyễn Thị Lan",
        [UserRole.Admin] = "Trần Văn Kiên"
    };

    public UserRole CurrentRole { get; private set; } = UserRole.Reader;

    public string DisplayName => Names[CurrentRole];

    public string Initials
    {
        get
        {
            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? "?" : string.Concat(parts[^1][0], parts[0][0]);
        }
    }

    public string RoleDisplayName => CurrentRole switch
    {
        UserRole.Reader => "Độc giả",
        UserRole.Librarian => "Thủ thư",
        UserRole.Admin => "Quản trị viên",
        _ => string.Empty
    };

    public event EventHandler? SessionChanged;

    public void SwitchRole(UserRole role)
    {
        if (role == CurrentRole)
        {
            return;
        }

        CurrentRole = role;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
