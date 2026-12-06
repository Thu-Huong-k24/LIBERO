using System.IO;
using System.Windows;
using LIBERO.Config;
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
        var tokens = new InMemoryTokenStore();
        SessionTokenBinding.Attach(session, tokens); // mọi đường đăng xuất đều xóa token
        var api = ApiClientFactory.Create(apiOptions, tokens, new UiApiFailureHandler(session, toasts, tokens));

        // Mỗi lát cắt (FE-101, FE-201, ...) chỉ thay đối số `api:` của nhóm mình bằng () => new ApiXxxService(api, ...).
        // Chưa có adapter mà bật cờ thì ServiceSelector báo lỗi ngay lúc khởi động.
<<<<<<< HEAD
        var authService = ServiceSelector.Pick<IAuthService>("Auth", apiOptions.UseAuth, () => new MockAuthService(), () => new ApiAuthService(api, tokens));
        var books = ServiceSelector.Pick<IBookService>("Catalog/Books", apiOptions.UseCatalog || apiOptions.UseBooks, () => new MockBookService(), api: null, flags: "Api:UseCatalog hoặc Api:UseBooks");
=======
        var authService = ServiceSelector.Pick<IAuthService>("Auth", apiOptions.UseAuth, () => new MockAuthService(), api: null);
        var books = ServiceSelector.Pick<IBookService>("Catalog/Books", apiOptions.UseCatalog || apiOptions.UseBooks, () => new MockBookService(), api: () => new ApiBookService(api), flags: "Api:UseCatalog hoặc Api:UseBooks");
>>>>>>> 12aab57a8069a64c6bf6539f7c95ef3ceedb3b35
        var loans = ServiceSelector.Pick<ILoanService>("Loans", apiOptions.UseLoans, () => new MockLoanService(), api: null);
        var users = ServiceSelector.Pick<IUserService>("Users", apiOptions.UseUsers, () => new MockUserService(), api: null);
        var reservations = ServiceSelector.Pick<IReservationService>("Reservations", apiOptions.UseReservations, () => new MockReservationService(), api: null);
        var settings = ServiceSelector.Pick<ISystemSettingsService>("Config", apiOptions.UseConfig, () => new MockSystemSettingsService(), api: null);

        INavigationService? navigation = null;
        var pageFactory = new PageFactory(
            session, toasts, dialogs, books, loans, users,
            reservations, new MockFavoriteService(), new CsvBookExportService(), new FileDialogService(),
            new MockReportService(), new CsvReportExportService(), new MockAuditLogService(), settings, () => navigation!);
        navigation = new NavigationService(pageFactory);

        var notifications = new NotificationDrawerViewModel(session, new MockNotificationService(), navigation);
        var auth = new AuthViewModel(authService, ThemeManager, toasts, TimeProvider.System);
        var shell = new ShellViewModel(ThemeManager, session, navigation, dialogs, toasts, notifications, auth, users);

        var window = new MainWindow { DataContext = shell };
        MainWindow = window;
        window.Show();
    }
}
