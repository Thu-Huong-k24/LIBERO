using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Theming;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Auth;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Dialogs;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Shell;

/// <summary>
/// ViewModel của khung ứng dụng (MainWindow): sidebar, thanh trên, điều hướng, đổi theme, menu tài khoản,
/// ngăn thông báo, hộp thoại và toast. Không chứa nghiệp vụ sách/mượn trả.
/// </summary>
public sealed class ShellViewModel : ViewModelBase
{
    private const double SidebarExpandedWidth = 252;
    private const double SidebarCollapsedWidth = 76;

    private readonly IThemeService _theme;
    private readonly ISessionContext _session;
    private readonly INavigationService _navigation;
    private readonly IUserService _users;

    private bool _isSidebarExpanded = true;
    private bool _isUserMenuOpen;
    private bool _isAuthenticated;
    private PageViewModelBase? _searchSource;
    private PageViewModelBase? _currentPage;
    private string _searchText = string.Empty;
    private string _searchPlaceholder = string.Empty;
    private bool _canSearch;

    public ShellViewModel(
        IThemeService theme,
        ISessionContext session,
        INavigationService navigation,
        IDialogService dialogs,
        IToastService toasts,
        NotificationDrawerViewModel notifications,
        AuthViewModel auth,
        IUserService users)
    {
        _theme = theme;
        _session = session;
        _navigation = navigation;
        _users = users;
        Dialogs = dialogs;
        Toasts = toasts;
        Notifications = notifications;
        Auth = auth;

        NavigateCommand = new RelayCommand(p =>
        {
            if (p is AppRoute route)
            {
                _navigation.NavigateRoot(route);
            }
        });
        GoBackCommand = new RelayCommand(_ => _navigation.GoBack(), _ => _navigation.CanGoBack);
        ToggleSidebarCommand = new RelayCommand(_ => IsSidebarExpanded = !IsSidebarExpanded);
        ToggleThemeCommand = new RelayCommand(_ => _theme.Toggle());
        ToggleUserMenuCommand = new RelayCommand(_ => IsUserMenuOpen = !IsUserMenuOpen);
        CloseUserMenuCommand = new RelayCommand(_ => IsUserMenuOpen = false);
        ProfileCommand = new AsyncRelayCommand(OpenProfileAsync);
        LogoutCommand = new AsyncRelayCommand(LogoutAsync);
        ClearSearchCommand = new RelayCommand(_ => SearchText = string.Empty);
        EscapeCommand = new RelayCommand(_ => HandleEscape());

        _navigation.Navigated += OnNavigated;
        Auth.SignedIn += OnSignedIn;
        _session.SessionChanged += OnSessionChanged;
        _theme.ThemeChanged += (_, _) => OnPropertyChanged(nameof(IsDarkTheme));
        Notifications.PropertyChanged += (_, _) => CommandManager.InvalidateRequerySuggested();
        Auth.PropertyChanged += (_, _) => OnPropertyChanged(nameof(WindowTitle));

        // Chưa đăng nhập thì chưa có trang nào: trang đầu tiên được tạo khi đăng nhập (OnSignedIn) theo vai trò của tài khoản.
        BuildNavigation();
    }

    public IDialogService Dialogs { get; }

    public IToastService Toasts { get; }

    public NotificationDrawerViewModel Notifications { get; }

    /// <summary>Màn xác thực (đăng nhập / đăng ký / quên mật khẩu), hiện khi chưa đăng nhập.</summary>
    public AuthViewModel Auth { get; }

    /// <summary>false: hiện màn xác thực thay cho khung ứng dụng. Chưa phải xác thực thật (xem AuthViewModel).</summary>
    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        private set
        {
            if (SetProperty(ref _isAuthenticated, value))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    /// <summary>
    /// Tên màn hình hiện tại, hiển thị ở giữa thanh tiêu đề cửa sổ. Chưa đăng nhập: theo biểu mẫu xác thực đang mở
    /// (Đăng nhập / Đăng ký / Quên mật khẩu); đã đăng nhập: tiêu đề của route hiện tại trong RouteCatalog.
    /// </summary>
    public string WindowTitle
    {
        get => RouteCatalog.GetWindowTitle(
            IsAuthenticated, Auth.IsForgotMode, Auth.SelectedTabIndex, _navigation.CurrentRoute, _session.CurrentRole);
    }

    public ObservableCollection<object> NavItems { get; } = new();

    public PageViewModelBase? CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public bool CanGoBack => _navigation.CanGoBack;

    public bool IsSidebarExpanded
    {
        get => _isSidebarExpanded;
        set
        {
            if (SetProperty(ref _isSidebarExpanded, value))
            {
                OnPropertyChanged(nameof(SidebarWidth));
            }
        }
    }

    public double SidebarWidth => IsSidebarExpanded ? SidebarExpandedWidth : SidebarCollapsedWidth;

    public bool IsUserMenuOpen
    {
        get => _isUserMenuOpen;
        set => SetProperty(ref _isUserMenuOpen, value);
    }

    public bool IsDarkTheme => _theme.CurrentTheme == AppTheme.Dark;

    public string DisplayName => _session.DisplayName;

    public string Initials => _session.Initials;

    public string RoleDisplayName => _session.RoleDisplayName;

    public UserRole CurrentRole => _session.CurrentRole;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                OnPropertyChanged(nameof(HasSearchText));
                if (_navigation.CurrentPage is ISearchablePage page && page.CanSearch)
                {
                    page.ApplySearch(value);
                }
            }
        }
    }

    public bool HasSearchText => !string.IsNullOrEmpty(_searchText);

    public string SearchPlaceholder
    {
        get => _searchPlaceholder;
        private set => SetProperty(ref _searchPlaceholder, value);
    }

    public bool CanSearch
    {
        get => _canSearch;
        private set => SetProperty(ref _canSearch, value);
    }

    public ICommand NavigateCommand { get; }
    public ICommand GoBackCommand { get; }
    public ICommand ToggleSidebarCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public ICommand ToggleUserMenuCommand { get; }
    public ICommand CloseUserMenuCommand { get; }
    public ICommand ProfileCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand EscapeCommand { get; }

    /// <summary>Mở ngăn thông báo (lệnh nằm trong ViewModel của ngăn).</summary>
    public ICommand OpenNotificationsCommand => Notifications.OpenCommand;

    /// <summary>View báo vị trí cuộn cần đặt sau khi điều hướng (0 = đầu trang).</summary>
    public event Action<double>? ScrollRequested;

    /// <summary>View cung cấp hàm đọc vị trí cuộn hiện tại để NavigationService lưu lại.</summary>
    public void AttachScrollProvider(Func<double> provider) => _navigation.ScrollOffsetProvider = provider;

    private void OnNavigated(object? sender, NavigatedEventArgs e)
    {
        if (_searchSource != null)
        {
            _searchSource.SearchTextPushed -= OnPageSearchTextPushed;
            _searchSource.PropertyChanged -= OnSearchSourcePropertyChanged;
        }

        _searchSource = e.Page;
        _searchSource.SearchTextPushed += OnPageSearchTextPushed;
        _searchSource.PropertyChanged += OnSearchSourcePropertyChanged;

        CurrentPage = e.Page;
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(WindowTitle));

        // Đổi trang: ô tìm kiếm lấy nội dung lọc mà trang đang giữ (mặc định rỗng) và cấu hình ô tìm kiếm của trang.
        _searchText = e.Page.InitialSearchText;
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(HasSearchText));
        SearchPlaceholder = e.Page.SearchPlaceholder;
        CanSearch = e.Page.CanSearch;

        UpdateNavSelection(e.Route);
        ScrollRequested?.Invoke(e.ScrollOffset);
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnSearchSourcePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_searchSource is null)
            return;

        if (e.PropertyName == nameof(PageViewModelBase.CanSearch))
            CanSearch = _searchSource.CanSearch;
        else if (e.PropertyName == nameof(PageViewModelBase.SearchPlaceholder))
            SearchPlaceholder = _searchSource.SearchPlaceholder;
    }

    /// <summary>Trang có ô lọc riêng: hiển thị cùng nội dung ở ô trên cùng, không lọc lại.</summary>
    private void OnPageSearchTextPushed(string text)
    {
        _searchText = text;
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(HasSearchText));
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(Initials));
        OnPropertyChanged(nameof(RoleDisplayName));
        OnPropertyChanged(nameof(CurrentRole));
        OnPropertyChanged(nameof(WindowTitle));
        if (!_session.IsSignedIn)
        {
            // Phiên bị kết thúc từ bên ngoài (token hết hạn hoặc tài khoản bị khóa, FE-001): về màn đăng nhập như đăng xuất.
            // Đăng xuất chủ động đã đặt IsAuthenticated = false trước khi gọi SignOut nên không chạy lại đoạn này.
            if (IsAuthenticated)
            {
                Notifications.Close();
                IsUserMenuOpen = false;
                IsAuthenticated = false;
                Auth.Reset();
            }

            return;
        }

        BuildNavigation();
        _navigation.NavigateRoot(AppRoute.Dashboard);
    }

    private void BuildNavigation()
    {
        NavItems.Clear();
        string? lastGroup = null;
        foreach (var definition in RouteCatalog.GetNavigation(_session.CurrentRole))
        {
            if (definition.Group != null && definition.Group != lastGroup)
            {
                NavItems.Add(new NavGroupHeaderViewModel(definition.Group));
            }

            lastGroup = definition.Group;
            NavItems.Add(new NavItemViewModel(definition.Route, definition.Title, definition.Icon));
        }

        UpdateNavSelection(_navigation.CurrentRoute);
    }

    private void UpdateNavSelection(AppRoute current)
    {
        var highlighted = RouteCatalog.GetHighlightedNavRoute(current, _session.CurrentRole);
        foreach (var item in NavItems.OfType<NavItemViewModel>())
        {
            item.IsSelected = item.Route == highlighted;
        }
    }

    private async Task OpenProfileAsync(object? parameter)
    {
        IsUserMenuOpen = false;
        if (_session.CurrentRole == UserRole.Reader)
        {
            _navigation.Navigate(AppRoute.Account);
            return;
        }

        var lookup = await _users.GetUserAsync(_session.UserId);
        if (!lookup.Success)
        {
            Toasts.Show(lookup.Message ?? "Không tải được hồ sơ người dùng.", ToastKind.Danger, "Hồ sơ");
            return;
        }

        var user = lookup.Value;
        if (user == null)
        {
            Toasts.Show("Không tìm thấy hồ sơ người dùng.", ToastKind.Danger, "Hồ sơ");
            return;
        }

        await Dialogs.ShowAsync(new StaffProfileDialogViewModel(user, _users, Toasts));
    }

    private async Task LogoutAsync(object? parameter)
    {
        IsUserMenuOpen = false;
        var confirmed = await Dialogs.ConfirmAsync(
            "Đăng xuất?",
            "Bạn có chắc muốn đăng xuất khỏi LIBERO?",
            "Đăng xuất",
            "Hủy",
            isDanger: true);
        if (!confirmed)
        {
            return;
        }

        Notifications.Close();
        IsUserMenuOpen = false;
        IsAuthenticated = false;
        _session.SignOut();
        Auth.Reset();
        Toasts.Show("Bạn đã đăng xuất.", ToastKind.Info, "Đăng xuất");
    }

    /// <summary>Đăng nhập thành công: lưu phiên theo tài khoản (vai trò từ tài khoản), vào khung ứng dụng ở trang chủ của vai trò đó.</summary>
    private void OnSignedIn(AuthenticatedUser user)
    {
        IsUserMenuOpen = false;
        IsAuthenticated = true;

        // SessionChanged -> OnSessionChanged dựng lại menu theo vai trò và về trang chủ (luôn chạy, kể cả khi vai trò trùng phiên trước)
        _session.SignIn(user);

        Toasts.Show($"Xin chào, {_session.DisplayName}.", ToastKind.Success, "Đăng nhập thành công");
    }

    /// <summary>Esc: đóng hộp thoại, rồi ngăn thông báo, rồi menu tài khoản.</summary>
    private void HandleEscape()
    {
        if (Dialogs.ActiveDialog != null)
        {
            Dialogs.CancelActive();
        }
        else if (Notifications.IsOpen)
        {
            Notifications.Close();
        }
        else if (IsUserMenuOpen)
        {
            IsUserMenuOpen = false;
        }
    }
}
