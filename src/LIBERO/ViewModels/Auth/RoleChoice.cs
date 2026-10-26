using LIBERO.Models;

namespace LIBERO.ViewModels.Auth;

/// <summary>Một lựa chọn trong ô "Vai trò (demo)" trên màn đăng nhập.</summary>
public sealed record RoleChoice(UserRole Role, string Title);
