using LIBERO.Models;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.Services.Navigation;

/// <summary>
/// Tạo ViewModel cho từng route. Giai đoạn 2: mọi route trả về trang placeholder.
/// Các giai đoạn sau thay từng nhánh bằng ViewModel thật mà không đổi NavigationService.
/// </summary>
public sealed class PageFactory : IPageFactory
{
    private readonly ISessionContext _session;
    private readonly IToastService _toasts;
    private readonly IDialogService _dialogs;
    private readonly Func<INavigationService> _navigation;

    /// <param name="navigation">
    /// Trả về NavigationService. Truyền dạng hàm để tránh vòng phụ thuộc (NavigationService cần PageFactory).
    /// </param>
    public PageFactory(ISessionContext session, IToastService toasts, IDialogService dialogs, Func<INavigationService> navigation)
    {
        _session = session;
        _toasts = toasts;
        _dialogs = dialogs;
        _navigation = navigation;
    }

    public PageViewModelBase Create(AppRoute route, object? parameter)
    {
        var role = _session.CurrentRole;
        var info = RouteCatalog.GetPageInfo(route, role);

        var links = RouteCatalog.GetRelatedRoutes(route, role)
            .Select(related => new RouteLinkViewModel(
                RouteCatalog.GetTitle(related, role),
                new RelayCommand(_ => _navigation().Navigate(related, related == AppRoute.BookDetail ? 0 : null))))
            .ToList();

        return new PlaceholderPageViewModel(route, info, parameter, links, _toasts, _dialogs);
    }
}
