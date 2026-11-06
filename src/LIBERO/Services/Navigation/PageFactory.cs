using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Testing;

namespace LIBERO.Services.Navigation;

/// <summary>
/// Tạo ViewModel cho từng route. Giai đoạn 5-6: 5 màn hình của Độc giả và 5 màn hình của Thủ thư đã có ViewModel thật; các route còn lại
/// vẫn là trang placeholder và sẽ được thay dần ở các giai đoạn sau mà không đổi NavigationService.
/// </summary>
public sealed class PageFactory : IPageFactory
{
    private readonly ISessionContext _session;
    private readonly IToastService _toasts;
    private readonly IDialogService _dialogs;
    private readonly Func<INavigationService> _navigation;
    private readonly IBookService _books;
    private readonly ILoanService _loans;
    private readonly IUserService _users;
    private readonly IReservationService _reservations;
    private readonly IFavoriteService _favorites;
    private readonly IBookExportService _export;
    private readonly IFileDialogService _files;

    /// <param name="navigation">
    /// Trả về NavigationService. Truyền dạng hàm để tránh vòng phụ thuộc (NavigationService cần PageFactory).
    /// </param>
    public PageFactory(
        ISessionContext session,
        IToastService toasts,
        IDialogService dialogs,
        IBookService books,
        ILoanService loans,
        IUserService users,
        IReservationService reservations,
        IFavoriteService favorites,
        IBookExportService export,
        IFileDialogService files,
        Func<INavigationService> navigation)
    {
        _export = export;
        _files = files;
        _reservations = reservations;
        _favorites = favorites;
        _books = books;
        _loans = loans;
        _users = users;
        _session = session;
        _toasts = toasts;
        _dialogs = dialogs;
        _navigation = navigation;
    }

    public PageViewModelBase Create(AppRoute route, object? parameter)
    {
        if (route == AppRoute.ControlGallery)
        {
            return new DataControlsGalleryViewModel(_books, _loans, _users, _toasts);
        }

        var role = _session.CurrentRole;

        if (role == UserRole.Reader)
        {
            var reader = CreateReaderPage(route, parameter);
            if (reader != null)
            {
                return reader;
            }
        }

        if (role == UserRole.Librarian)
        {
            var librarian = CreateLibrarianPage(route, parameter);
            if (librarian != null)
            {
                return librarian;
            }
        }

        var info = RouteCatalog.GetPageInfo(route, role);

        var links = RouteCatalog.GetRelatedRoutes(route, role)
            .Select(related => new RouteLinkViewModel(
                RouteCatalog.GetTitle(related, role),
                new RelayCommand(_ => _navigation().Navigate(related, related == AppRoute.BookDetail ? "B001" : null))))
            .ToList();

        return new PlaceholderPageViewModel(route, info, parameter, links, _toasts, _dialogs);
    }

    /// <summary>ViewModel thật của các màn hình Thủ thư (Giai đoạn 6); null nếu route chưa có màn hình thật cho vai trò này.</summary>
    private PageViewModelBase? CreateLibrarianPage(AppRoute route, object? parameter) => route switch
    {
        AppRoute.Dashboard => new LibrarianDashboardViewModel(_books, _loans, _reservations, _session, _navigation()),
        AppRoute.Desk => new DeskViewModel(_loans, _books, _reservations, _dialogs, _toasts, parameter is int tab ? tab : 0),
        AppRoute.BookManagement => new ManageBooksViewModel(_books, _export, _files, _toasts, _navigation()),
        AppRoute.AddEditBook => new AddEditBookViewModel(_books, _files, _toasts, _navigation(), parameter as string),
        _ => null
    };

    /// <summary>ViewModel thật của 5 màn hình Độc giả; null nếu route chưa có màn hình thật cho vai trò này.</summary>
    private PageViewModelBase? CreateReaderPage(AppRoute route, object? parameter) => route switch
    {
        AppRoute.Dashboard => new ReaderDashboardViewModel(_books, _loans, _reservations, _session, _navigation()),
        AppRoute.Browse => new BrowseBooksViewModel(_books, _navigation(), parameter as string),
        AppRoute.BookDetail => new BookDetailViewModel(_books, _reservations, _favorites, _session, _dialogs, _toasts, _navigation(), parameter),
        AppRoute.Reservations => new ReservationsViewModel(_reservations, _session, _dialogs, _toasts, _navigation()),
        AppRoute.MyLoans => new MyLoansViewModel(_loans, _session, _toasts, _navigation()),
        _ => null
    };
}
