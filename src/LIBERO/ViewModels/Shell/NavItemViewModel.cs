using LIBERO.Models;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Shell;

/// <summary>Một mục điều hướng trên sidebar.</summary>
public sealed class NavItemViewModel : ViewModelBase
{
    private bool _isSelected;

    public NavItemViewModel(AppRoute route, string title, string icon)
    {
        Route = route;
        Title = title;
        Icon = icon;
    }

    public AppRoute Route { get; }
    public string Title { get; }
    public string Icon { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>Tiêu đề nhóm trên sidebar (vd. "Quản lý", "Cá nhân").</summary>
public sealed class NavGroupHeaderViewModel
{
    public NavGroupHeaderViewModel(string title)
    {
        Title = title;
    }

    public string Title { get; }
}
