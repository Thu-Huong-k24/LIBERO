using System.Windows.Input;
using LIBERO.Config;
using LIBERO.Helpers;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>Khôi phục mật khẩu 3 bước: nhập email, nhập mã OTP, đặt mật khẩu mới.</summary>
public sealed class ForgotPasswordViewModel : AuthFormViewModelBase
{
    private readonly IAuthService _authService;
    private int _step = 1;
    private string _email = string.Empty;
    private string _otp = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _emailError = string.Empty;
    private string _otpError = string.Empty;
    private string _newPasswordError = string.Empty;
    private string _confirmPasswordError = string.Empty;

    public ForgotPasswordViewModel(IAuthService authService)
    {
        _authService = authService;
        SendOtpCommand = new AsyncRelayCommand(SendOtpAsync);
        VerifyOtpCommand = new AsyncRelayCommand(VerifyOtpAsync);
        ResetPasswordCommand = new AsyncRelayCommand(ResetPasswordAsync);
        BackCommand = new RelayCommand(_ => GoBack(), _ => !IsBusy);
    }

    public int Step
    {
        get => _step;
        private set
        {
            if (SetProperty(ref _step, value))
            {
                OnPropertyChanged(nameof(StepText));
                OnPropertyChanged(nameof(IsStep1));
                OnPropertyChanged(nameof(IsStep2));
                OnPropertyChanged(nameof(IsStep3));
            }
        }
    }

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;

    public string StepText => $"Bước {Step} / 3";

    public bool ShowDemoOtpHint => AppConfig.IsDemoMode && _authService is not ApiAuthService;

    public string DemoOtpHint => $"Bản demo: mã OTP mẫu là {MockAuthService.DemoOtp}.";

    public string Email
    {
        get => _email;
        set { if (SetProperty(ref _email, value)) { EmailError = string.Empty; } }
    }

    public string Otp
    {
        get => _otp;
        set { if (SetProperty(ref _otp, value)) { OtpError = string.Empty; } }
    }

    public string NewPassword
    {
        get => _newPassword;
        set { if (SetProperty(ref _newPassword, value)) { NewPasswordError = string.Empty; } }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set { if (SetProperty(ref _confirmPassword, value)) { ConfirmPasswordError = string.Empty; } }
    }

    public string EmailError { get => _emailError; private set => SetProperty(ref _emailError, value); }
    public string OtpError { get => _otpError; private set => SetProperty(ref _otpError, value); }
    public string NewPasswordError { get => _newPasswordError; private set => SetProperty(ref _newPasswordError, value); }
    public string ConfirmPasswordError { get => _confirmPasswordError; private set => SetProperty(ref _confirmPasswordError, value); }

    public ICommand SendOtpCommand { get; }
    public ICommand VerifyOtpCommand { get; }
    public ICommand ResetPasswordCommand { get; }

    /// <summary>Mũi tên quay lại: lùi một bước; ở bước 1 thì thoát về màn đăng nhập.</summary>
    public ICommand BackCommand { get; }

    /// <summary>Người dùng thoát khỏi luồng khôi phục (quay lại đăng nhập).</summary>
    public event Action? Cancelled;

    /// <summary>Đặt lại mật khẩu xong.</summary>
    public event Action? Completed;

    /// <summary>Bắt đầu luồng mới; có thể điền sẵn email người dùng đã gõ ở màn đăng nhập.</summary>
    public void Begin(string? suggestedEmail)
    {
        Reset();
        if (FormValidation.IsValidEmail(suggestedEmail))
        {
            Email = suggestedEmail!.Trim();
        }
    }

    public void Reset()
    {
        Step = 1;
        Email = string.Empty;
        Otp = string.Empty;
        NewPassword = string.Empty;
        ConfirmPassword = string.Empty;
        GeneralError = string.Empty;
    }

    private void GoBack()
    {
        GeneralError = string.Empty;
        if (Step > 1)
        {
            Step -= 1;
        }
        else
        {
            Cancelled?.Invoke();
        }
    }

    private async Task SendOtpAsync(object? parameter)
    {
        GeneralError = string.Empty;
        EmailError = string.IsNullOrWhiteSpace(Email)
            ? "Nhập email đã đăng ký."
            : FormValidation.IsValidEmail(Email) ? string.Empty : "Email không hợp lệ.";
        if (EmailError.Length > 0)
        {
            return;
        }

        await RunAsync(() => _authService.RequestPasswordResetAsync(Email.Trim()), () => Step = 2);
    }

    private async Task VerifyOtpAsync(object? parameter)
    {
        GeneralError = string.Empty;
        OtpError = FormValidation.IsValidOtp(Otp) ? string.Empty : "Mã OTP gồm 6 chữ số.";
        if (OtpError.Length > 0)
        {
            return;
        }

        await RunAsync(() => _authService.VerifyOtpAsync(Email.Trim(), Otp.Trim()), () => Step = 3);
    }

    private async Task ResetPasswordAsync(object? parameter)
    {
        GeneralError = string.Empty;
        NewPasswordError = string.IsNullOrEmpty(NewPassword)
            ? "Nhập mật khẩu mới."
            : NewPassword.Length < FormValidation.MinPasswordLength
                ? $"Mật khẩu tối thiểu {FormValidation.MinPasswordLength} ký tự."
                : string.Empty;
        ConfirmPasswordError = string.IsNullOrEmpty(ConfirmPassword)
            ? "Nhập lại mật khẩu mới."
            : ConfirmPassword == NewPassword ? string.Empty : "Mật khẩu nhập lại không khớp.";
        if (NewPasswordError.Length > 0 || ConfirmPasswordError.Length > 0)
        {
            return;
        }

        await RunAsync(() => _authService.ResetPasswordAsync(Email.Trim(), Otp.Trim(), NewPassword), () => Completed?.Invoke());
    }

    private async Task RunAsync(Func<Task<AuthResult>> call, Action onSuccess)
    {
        IsBusy = true;
        try
        {
            var result = await call();
            if (result.Success)
            {
                onSuccess();
            }
            else
            {
                GeneralError = result.ErrorMessage ?? "Thao tác không thành công.";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
