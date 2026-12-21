using System.IO;
using System.Windows;
using LIBERO.Config;
using LIBERO.Controls;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Notifications;
using LIBERO.Services.Session;
using LIBERO.Services.Theming;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Auth;
using LIBERO.ViewModels.Shell;
using LIBERO.Services.Time;

namespace LIBERO;

/// <summary>
/// Điểm khởi động và nơi dựng các dịch vụ (composition root). Mặc định dịch vụ mock/demo;
/// từng nhóm chuyển sang API thật bằng cờ Api:UseXxx khi adapter ApiXxxService đã có.
/// </summary>
public partial class App : Application
{
    /// <summary>Dịch vụ đổi theme dùng chung (cũng dùng bởi cửa sổ thử nghiệm giao diện).</summary>
    public static IThemeService ThemeManager { get; } = new ThemeService();

    protected override void OnStartup(StartupEventArgs e)
    {
        // Theme trước khi tạo cửa sổ, theo cài đặt chế độ ứng dụng của Windows
        ThemeManager.ApplySystemTheme();
        base.OnStartup(e);

        var session = new DemoSessionContext();
        var toasts = new ToastService();
        var dialogs = new DialogService();

        // FE-001: kết nối API và cờ chọn mock/API theo nhóm (mặc định tắt hết = chạy mock như trước).
        // Cờ cấu hình trong libero.settings.json cạnh tệp chạy hoặc biến môi trường Api__UseXxx; xem ApiOptions.
        var apiOptions = ApiOptions.Load(Path.Combine(AppContext.BaseDirectory, ApiOptions.SettingsFileName), Environment.GetEnvironmentVariable);
        BookCover.RemoteImageBaseUri = apiOptions.AnyEnabled ? apiOptions.BaseUri : null;
        var tokens = new InMemoryTokenStore();
        SessionTokenBinding.Attach(session, tokens); // mọi đường đăng xuất đều xóa token
        var api = ApiClientFactory.Create(apiOptions, tokens, new UiApiFailureHandler(session, toasts, tokens));

        // Mỗi lát cắt (FE-101, FE-201, ...) chỉ thay đối số `api:` của nhóm mình bằng () => new ApiXxxService(api, ...).
        // Chưa có adapter mà bật cờ thì ServiceSelector báo lỗi ngay lúc khởi động.
        var authService = ServiceSelector.Pick<IAuthService>("Auth", apiOptions.UseAuth, () => new MockAuthService(), () => new ApiAuthService(api, tokens));
        var useBooksApi = apiOptions.UseCatalog || apiOptions.UseBooks;
        var books = ServiceSelector.Pick<IBookService>("Catalog/Books", useBooksApi, () => new MockBookService(), api: () => new ApiBookService(api), flags: "Api:UseCatalog hoặc Api:UseBooks");
        var favorites = ServiceSelector.Pick<IFavoriteService>("Catalog/Books", useBooksApi, () => new MockFavoriteService(), api: () => new ApiFavoriteService(api), flags: "Api:UseCatalog hoặc Api:UseBooks");
        var reviews = ServiceSelector.Pick<IReviewService>("Catalog/Books", useBooksApi, () => new MockReviewService(), api: () => new ApiReviewService(api), flags: "Api:UseCatalog hoặc Api:UseBooks");
        var loans = ServiceSelector.Pick<ILoanService>("Loans", apiOptions.UseLoans, () => new MockLoanService(), api: () => new ApiLoanService(api, books));
        var users = ServiceSelector.Pick<IUserService>("Users", apiOptions.UseUsers, () => new MockUserService(), api: () => new ApiUserService(api, session));
        var reservations = ServiceSelector.Pick<IReservationService>("Reservations", apiOptions.UseReservations, () => new MockReservationService(), api: () => new ApiReservationService(api));
        var settings = ServiceSelector.Pick<ISystemSettingsService>("Config", apiOptions.UseConfig, () => new MockSystemSettingsService(), api: () => new ApiSystemSettingsService(api));
        var auditLogs = ServiceSelector.Pick<IAuditLogService>("Config", apiOptions.UseConfig, () => new MockAuditLogService(), api: () => new ApiAuditLogService(api));
        var reports = ServiceSelector.Pick<IReportService>("Reports", apiOptions.UseReports, () => new MockReportService(), api: () => new ApiReportService(api));
        IClock clock = apiOptions.AnyEnabled ? SystemClock.Instance : MockClock.Instance;
        var notificationService = ServiceSelector.Pick<INotificationService>(
            "Notifications",
            apiOptions.UseNotifications,
            () => new MockNotificationService(),
            api: () => new ApiNotificationService(api, clock));

        INavigationService? navigation = null;
        var pageFactory = new PageFactory(
            session, toasts, dialogs, books, loans, users,
            reservations, favorites, new CsvBookExportService(), new FileDialogService(),
            reports, new CsvReportExportService(), auditLogs, settings, () => navigation!,
            // Có nhóm nào nối API thật thì dùng giờ máy; toàn mock thì dùng đồng hồ của dữ liệu mẫu để số liệu mock nhất quán.
            clock,
            canEditBookCopies: !useBooksApi,
            reviews: reviews);
        navigation = new NavigationService(pageFactory);

        var notifications = new NotificationDrawerViewModel(session, notificationService, navigation, toasts);
        var auth = new AuthViewModel(authService, ThemeManager, toasts, TimeProvider.System, apiOptions.AnyEnabled ? new ApiOpeningHoursService(api) : null, new FileRememberedLoginStore());
        var shell = new ShellViewModel(ThemeManager, session, navigation, dialogs, toasts, notifications, auth, users);

        var window = new MainWindow { DataContext = shell };
        MainWindow = window;
        window.Show();
    }
}
