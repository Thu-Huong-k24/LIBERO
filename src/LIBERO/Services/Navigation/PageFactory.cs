using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Admin;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Reports;
using LIBERO.ViewModels.Testing;
using LIBERO.Services.Time;

namespace LIBERO.Services.Navigation;

/// <summary>
/// Tạo ViewModel cho từng route. Giai đoạn 5-6: 5 màn hình của Độc giả và 5 màn hình của Thủ thư đã có ViewModel thật; các route còn lại
/// vẫn là trang placeholder và sẽ được thay dần ở các giai đoạn sau mà không đổi NavigationService.
/// </summary>
public sealed class PageFactory : IPageFactory
{
    private readonly IClock _clock;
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
    private readonly IReportService _reports;
    private readonly IReportExportService _reportExport;
    private readonly IAuditLogService _audit;
    private readonly ISystemSettingsService _settings;
    private readonly IReviewService _reviews;
    private readonly bool _canEditBookCopies;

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
        IReportService reports,
        IReportExportService reportExport,
        IAuditLogService audit,
        ISystemSettingsService settings,
        Func<INavigationService> navigation,
        IClock? clock = null,
        bool? canEditBookCopies = null,
        IReviewService? reviews = null)
    {
        _clock = clock ?? MockClock.Instance;
        _canEditBookCopies = canEditBookCopies ?? books is not ApiBookService;
        _reviews = reviews ?? new MockReviewService();
        _reports = reports;
        _reportExport = reportExport;
        _audit = audit;
        _settings = settings;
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

        // Lớp bảo vệ phía giao diện theo BR-32: route không thuộc vai trò thì về Tổng quan (máy chủ sẽ kiểm tra lại khi có API).
        if (!RouteCatalog.IsRouteAllowed(route, role))
        {
            _toasts.Show("Bạn không có quyền truy cập màn hình này.", ToastKind.Warning, "Không đủ quyền");
            route = AppRoute.Dashboard;
            parameter = null;
        }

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

        if (role == UserRole.Admin)
        {
            var admin = CreateAdminPage(route, parameter);
            if (admin != null)
            {
                return admin;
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
        AppRoute.Dashboard => new LibrarianDashboardViewModel(_books, _loans, _reservations, _session, _navigation(), _clock),
        AppRoute.Desk => new DeskViewModel(_loans, _books, _reservations, _dialogs, _toasts, parameter is int tab ? tab : 0, _clock),
        AppRoute.BookManagement => new ManageBooksViewModel(_books, _export, _files, _toasts, _navigation(), _dialogs, _canEditBookCopies),
        AppRoute.AddEditBook => new AddEditBookViewModel(_books, _files, _toasts, _navigation(), parameter as string),
        AppRoute.Reports => new ReportsViewModel(_reports, _reportExport, _files, _toasts),
        _ => null
    };

    /// <summary>ViewModel thật của các màn hình Quản trị viên (Giai đoạn 7).</summary>
    private PageViewModelBase? CreateAdminPage(AppRoute route, object? parameter) => route switch
    {
        AppRoute.Dashboard => new AdminDashboardViewModel(_reports, _session, _navigation()),
        AppRoute.Users => new UserManagementViewModel(_users, _dialogs, _toasts, _session),
        AppRoute.Reports => new ReportsViewModel(_reports, _reportExport, _files, _toasts),
        AppRoute.SystemConfig => new SystemConfigViewModel(_settings, _audit, _dialogs, _toasts, parameter is int tab ? tab : 0),
        _ => null
    };

    /// <summary>ViewModel thật của 5 màn hình Độc giả; null nếu route chưa có màn hình thật cho vai trò này.</summary>
    private PageViewModelBase? CreateReaderPage(AppRoute route, object? parameter) => route switch
    {
        AppRoute.Dashboard => new ReaderDashboardViewModel(_books, _loans, _reservations, _session, _navigation(), _clock),
        AppRoute.Browse => new BrowseBooksViewModel(_books, _navigation(), parameter as string),
        AppRoute.BookDetail => new BookDetailViewModel(_books, _reservations, _favorites, _session, _dialogs, _toasts, _navigation(), parameter, _clock, _reviews),
        AppRoute.Reservations => new ReservationsViewModel(_reservations, _session, _dialogs, _toasts, _navigation(), _clock),
        AppRoute.MyLoans => new MyLoansViewModel(_loans, _session, _toasts, _navigation(), _clock, parameter is int tab ? tab : 0),
        AppRoute.Wishlist => new WishlistViewModel(_favorites, _books, _session, _toasts, _navigation()),
        AppRoute.Account => new AccountViewModel(_users, _loans, _session, _toasts),
        _ => null
    };
}
