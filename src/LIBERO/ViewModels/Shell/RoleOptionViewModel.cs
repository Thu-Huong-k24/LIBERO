using LIBERO.Models;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Shell;

/// <summary>Một lựa chọn trong menu "Xem với vai trò (demo)".</summary>
public sealed class RoleOptionViewModel : ViewModelBase
{
    public RoleOptionViewModel(UserRole role, string title, bool isCurrent)
    {
        Role = role;
        Title = title;
        IsCurrent = isCurrent;
    }

    public UserRole Role { get; }
    public string Title { get; }
    public bool IsCurrent { get; }
}
