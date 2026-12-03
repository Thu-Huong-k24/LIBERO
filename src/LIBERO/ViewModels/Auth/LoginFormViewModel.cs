using System.Windows.Input;
using LIBERO.Config;
using LIBERO.Models;
using LIBERO.Services.Auth;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>Biểu mẫu đăng nhập. Không có ô chọn vai trò: vai trò do tài khoản đăng nhập quyết định (IAuthService).</summary>
public sealed class LoginFormViewModel : AuthFormViewModelBase
{
    private readonly IAuthService _authService;
    private string _userName = string.Empty;
    private string _password = string.Empty;
    private bool _rememberMe = true;
    private string _userNameError = string.Empty;
    private string _passwordError = string.Empty;

    public LoginFormViewModel(IAuthService authService)
    {
        _authService = authService;
        SignInCommand = new AsyncRelayCommand(SignInAsync);
        ForgotPasswordCommand = new RelayCommand(_ => ForgotRequested?.Invoke(), _ => !IsBusy);
    }

    public bool IsDemoMode => AppConfig.IsDemoMode;

    public string UserName
    {
        get => _userName;
        set
        {
            if (SetProperty(ref _userName, value))
            {
                UserNameError = string.Empty;
            }
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
            {
                PasswordError = string.Empty;
            }
        }
    }

    public bool RememberMe
    {
        get => _rememberMe;
        set => SetProperty(ref _rememberMe, value);
    }

    public string UserNameError
    {
        get => _userNameError;
        private set => SetProperty(ref _userNameError, value);
    }

    public string PasswordError
    {
        get => _passwordError;
        private set => SetProperty(ref _passwordError, value);
    }

    public string SignInButtonText => IsBusy ? "Đang đăng nhập..." : "Đăng nhập";

    public ICommand SignInCommand { get; }

    public ICommand ForgotPasswordCommand { get; }

    /// <summary>Đăng nhập thành công; mang theo người dùng đã xác thực (gồm vai trò từ tài khoản).</summary>
    public event Action<AuthenticatedUser>? SignedIn;

    /// <summary>Người dùng bấm "Quên mật khẩu?".</summary>
    public event Action? ForgotRequested;

    /// <summary>Đặt lại biểu mẫu (khi đăng xuất): xóa lỗi và cả tên đăng nhập/mật khẩu để không giữ lại thông tin phiên cũ.</summary>
    public void Reset()
    {
        UserNameError = string.Empty;
        PasswordError = string.Empty;
        GeneralError = string.Empty;
        UserName = string.Empty;
        Password = string.Empty;
    }

    protected override void OnBusyChanged() => OnPropertyChanged(nameof(SignInButtonText));

    private async Task SignInAsync(object? parameter)
    {
        GeneralError = string.Empty;
        UserNameError = string.IsNullOrWhiteSpace(UserName) ? "Nhập tên đăng nhập hoặc email." : string.Empty;
        PasswordError = string.IsNullOrEmpty(Password) ? "Nhập mật khẩu." : string.Empty;
        if (UserNameError.Length > 0 || PasswordError.Length > 0)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _authService.SignInAsync(UserName.Trim(), Password);
            if (result.Success && result.User != null)
            {
                Password = string.Empty;
                SignedIn?.Invoke(result.User);
            }
            else if (result.Success)
            {
                GeneralError = "Máy chủ không trả về thông tin tài khoản.";
            }
            else
            {
                GeneralError = result.ErrorMessage ?? "Đăng nhập không thành công.";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
