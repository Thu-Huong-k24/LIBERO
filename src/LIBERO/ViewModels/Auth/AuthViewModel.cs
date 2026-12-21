using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Auth;
using LIBERO.Services.Theming;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>
/// Màn xác thực: hai tab (Đăng nhập, Đăng ký) và luồng Quên mật khẩu. Không phải xác thực bảo mật:
/// ở bản demo, đăng nhập đưa vào khung ứng dụng với vai trò đã chọn.
/// </summary>
public sealed class AuthViewModel : ViewModelBase
{
    private readonly IThemeService _theme;
    private readonly IToastService _toasts;
    private int _selectedTabIndex;
    private bool _isForgotMode;
    private ViewModelBase _currentForm;

    public AuthViewModel(
        IAuthService authService,
        IThemeService theme,
        IToastService toasts,
        TimeProvider timeProvider,
        IOpeningHoursService? openingHoursService = null,
        IRememberedLoginStore? rememberedLogin = null)
    {
        _theme = theme;
        _toasts = toasts;

        Login = new LoginFormViewModel(authService, rememberedLogin);
        Register = new RegisterFormViewModel(authService);
        Forgot = new ForgotPasswordViewModel(authService);
        OpeningHours = new OpeningHoursViewModel(timeProvider, openingHoursService);
        _currentForm = Login;

        Login.SignedIn += user => SignedIn?.Invoke(user);
        Login.ForgotRequested += ShowForgot;
        Register.Registered += OnRegistered;
        Forgot.Cancelled += HideForgot;
        Forgot.Completed += OnPasswordResetCompleted;

        _theme.ThemeChanged += (_, _) => OnPropertyChanged(nameof(IsDarkTheme));
        ToggleThemeCommand = new RelayCommand(_ => _theme.Toggle());
    }

    public LoginFormViewModel Login { get; }

    public RegisterFormViewModel Register { get; }

    public ForgotPasswordViewModel Forgot { get; }

    public OpeningHoursViewModel OpeningHours { get; }

    /// <summary>0 = Đăng nhập, 1 = Đăng ký.</summary>
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            if (SetProperty(ref _selectedTabIndex, value))
            {
                UpdateCurrentForm();
            }
        }
    }

    public bool IsForgotMode
    {
        get => _isForgotMode;
        private set => SetProperty(ref _isForgotMode, value);
    }

    public ViewModelBase CurrentForm
    {
        get => _currentForm;
        private set => SetProperty(ref _currentForm, value);
    }

    public bool IsDarkTheme => _theme.CurrentTheme == AppTheme.Dark;

    public ICommand ToggleThemeCommand { get; }

    /// <summary>Đăng nhập thành công (người dùng đã xác thực, vai trò theo tài khoản).</summary>
    public event Action<AuthenticatedUser>? SignedIn;

    /// <summary>Đưa màn xác thực về trạng thái ban đầu (sau khi đăng xuất).</summary>
    public void Reset()
    {
        IsForgotMode = false;
        SelectedTabIndex = 0;
        Login.Reset();
        Register.Reset();
        Forgot.Reset();
        UpdateCurrentForm();
    }

    private void ShowForgot()
    {
        Forgot.Begin(Login.UserName);
        IsForgotMode = true;
        CurrentForm = Forgot;
    }

    private void HideForgot()
    {
        IsForgotMode = false;
        UpdateCurrentForm();
    }

    private void OnRegistered(string email)
    {
        Login.UserName = email;
        Login.Password = string.Empty;
        SelectedTabIndex = 0;
        _toasts.Show(RegisterFormViewModel.SuccessMessage(Register.RegisteredUserCode), ToastKind.Success, "Đăng ký");
    }

    private void OnPasswordResetCompleted()
    {
        Login.UserName = Forgot.Email;
        Login.Password = string.Empty;
        HideForgot();
        _toasts.Show("Đã đặt lại mật khẩu. Hãy đăng nhập bằng mật khẩu mới.", ToastKind.Success, "Khôi phục mật khẩu");
    }

    private void UpdateCurrentForm()
    {
        if (!IsForgotMode)
        {
            CurrentForm = SelectedTabIndex == 1 ? Register : Login;
        }
    }
}
