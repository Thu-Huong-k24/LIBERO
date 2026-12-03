using System.Windows;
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
/// Điểm khởi động và nơi dựng các dịch vụ (composition root). Giai đoạn 2: dịch vụ mock/demo.
/// Các giai đoạn sau thay dịch vụ mock bằng dịch vụ thật tại đây.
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

        var users = new MockUserService();
        INavigationService? navigation = null;
        var pageFactory = new PageFactory(
            session, toasts, dialogs, new MockBookService(), new MockLoanService(), users,
            new MockReservationService(), new MockFavoriteService(), new CsvBookExportService(), new FileDialogService(),
            new MockReportService(), new CsvReportExportService(), new MockAuditLogService(), new MockSystemSettingsService(), () => navigation!);
        navigation = new NavigationService(pageFactory);

        var notifications = new NotificationDrawerViewModel(session, new MockNotificationService(), navigation);
        var auth = new AuthViewModel(new MockAuthService(), ThemeManager, toasts, TimeProvider.System);
        var shell = new ShellViewModel(ThemeManager, session, navigation, dialogs, toasts, notifications, auth, users);

        var window = new MainWindow { DataContext = shell };
        MainWindow = window;
        window.Show();
    }
}
