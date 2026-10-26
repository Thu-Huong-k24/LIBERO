using System.Windows.Input;
using LIBERO.Config;
using LIBERO.Models;
using LIBERO.Services.Auth;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>Biểu mẫu đăng nhập. Ô "Vai trò (demo)" chỉ có khi IsDemoMode = true.</summary>
public sealed class LoginFormViewModel : AuthFormViewModelBase
{
    private readonly IAuthService _authService;
    private string _userName = string.Empty;
    private string _password = string.Empty;
    private bool _rememberMe = true;
    private RoleChoice _selectedRole;
    private string _userNameError = string.Empty;
    private string _passwordError = string.Empty;

    public LoginFormViewModel(IAuthService authService)
    {
        _authService = authService;
        Roles = new[]
        {
            new RoleChoice(UserRole.Reader, "Độc giả"),
            new RoleChoice(UserRole.Librarian, "Thủ thư"),
            new RoleChoice(UserRole.Admin, "Quản trị viên")
        };
        _selectedRole = Roles[0];

        SignInCommand = new AsyncRelayCommand(SignInAsync);
        ForgotPasswordCommand = new RelayCommand(_ => ForgotRequested?.Invoke(), _ => !IsBusy);
        ApplyDemoDefaults();
    }

    public IReadOnlyList<RoleChoice> Roles { get; }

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

    public RoleChoice SelectedRole
    {
        get => _selectedRole;
        set
        {
            if (value != null)
            {
                SetProperty(ref _selectedRole, value);
            }
        }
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

    /// <summary>Đăng nhập thành công với vai trò đã chọn.</summary>
    public event Action<UserRole>? SignedIn;

    /// <summary>Người dùng bấm "Quên mật khẩu?".</summary>
    public event Action? ForgotRequested;

    /// <summary>Đặt lại biểu mẫu (khi đăng xuất): xóa lỗi, đưa về giá trị mẫu của bản demo.</summary>
    public void Reset()
    {
        UserNameError = string.Empty;
        PasswordError = string.Empty;
        GeneralError = string.Empty;
        SelectedRole = Roles[0];
        ApplyDemoDefaults();
    }

    protected override void OnBusyChanged() => OnPropertyChanged(nameof(SignInButtonText));

    private void ApplyDemoDefaults()
    {
        // Giá trị điền sẵn của prototype, chỉ ở bản demo
        UserName = AppConfig.IsDemoMode ? MockAuthService.ExistingEmail : string.Empty;
        Password = AppConfig.IsDemoMode ? "12345678" : string.Empty;
    }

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
            var result = await _authService.SignInAsync(UserName.Trim(), Password, SelectedRole.Role);
            if (result.Success)
            {
                var role = SelectedRole.Role;
                Password = string.Empty;
                SignedIn?.Invoke(role);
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
