using LIBERO.Models;
using LIBERO.ViewModels.Pages;

namespace LIBERO.Services.Navigation;

public sealed class NavigatedEventArgs : EventArgs
{
    public NavigatedEventArgs(AppRoute route, object? parameter, PageViewModelBase page, bool isBack, double scrollOffset)
    {
        Route = route;
        Parameter = parameter;
        Page = page;
        IsBack = isBack;
        ScrollOffset = scrollOffset;
    }

    public AppRoute Route { get; }
    public object? Parameter { get; }
    public PageViewModelBase Page { get; }

    /// <summary>true nếu đến từ GoBack (khôi phục trang cũ).</summary>
    public bool IsBack { get; }

    /// <summary>Vị trí cuộn cần khôi phục (0 khi đi tới trang mới).</summary>
    public double ScrollOffset { get; }
}

/// <summary>
/// Điều hướng kiểu prototype: mục sidebar xóa ngăn xếp (NavigateRoot);
/// nút/liên kết trong trang đẩy trang hiện tại vào ngăn xếp (Navigate) để có nút quay lại (GoBack).
/// </summary>
public interface INavigationService
{
    AppRoute CurrentRoute { get; }

    object? CurrentParameter { get; }

    PageViewModelBase? CurrentPage { get; }

    bool CanGoBack { get; }

    /// <summary>View cung cấp vị trí cuộn hiện tại để lưu trước khi rời trang.</summary>
    Func<double>? ScrollOffsetProvider { get; set; }

    event EventHandler<NavigatedEventArgs>? Navigated;

    void NavigateRoot(AppRoute route, object? parameter = null);

    void Navigate(AppRoute route, object? parameter = null);

    void GoBack();
}
