using System.Windows.Input;
using LIBERO.Helpers;
using LIBERO.Services.Auth;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>Biểu mẫu đăng ký tài khoản độc giả. Kiểm tra bắt buộc/định dạng phía giao diện.</summary>
public sealed class RegisterFormViewModel : AuthFormViewModelBase
{
    private readonly IAuthService _authService;
    private string _fullName = string.Empty;
    private string _email = string.Empty;
    private string _phone = string.Empty;
    private string _idNumber = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _fullNameError = string.Empty;
    private string _emailError = string.Empty;
    private string _phoneError = string.Empty;
    private string _idNumberError = string.Empty;
    private string _passwordError = string.Empty;
    private string _confirmPasswordError = string.Empty;

    public RegisterFormViewModel(IAuthService authService)
    {
        _authService = authService;
        RegisterCommand = new AsyncRelayCommand(RegisterAsync);
    }

    public string FullName
    {
        get => _fullName;
        set { if (SetProperty(ref _fullName, value)) { FullNameError = string.Empty; } }
    }

    public string Email
    {
        get => _email;
        set { if (SetProperty(ref _email, value)) { EmailError = string.Empty; } }
    }

    public string Phone
    {
        get => _phone;
        set { if (SetProperty(ref _phone, value)) { PhoneError = string.Empty; } }
    }

    public string IdNumber
    {
        get => _idNumber;
        set { if (SetProperty(ref _idNumber, value)) { IdNumberError = string.Empty; } }
    }

    public string Password
    {
        get => _password;
        set { if (SetProperty(ref _password, value)) { PasswordError = string.Empty; } }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set { if (SetProperty(ref _confirmPassword, value)) { ConfirmPasswordError = string.Empty; } }
    }

    public string FullNameError { get => _fullNameError; private set => SetProperty(ref _fullNameError, value); }
    public string EmailError { get => _emailError; private set => SetProperty(ref _emailError, value); }
    public string PhoneError { get => _phoneError; private set => SetProperty(ref _phoneError, value); }
    public string IdNumberError { get => _idNumberError; private set => SetProperty(ref _idNumberError, value); }
    public string PasswordError { get => _passwordError; private set => SetProperty(ref _passwordError, value); }
    public string ConfirmPasswordError { get => _confirmPasswordError; private set => SetProperty(ref _confirmPasswordError, value); }

    public string RegisterButtonText => IsBusy ? "Đang tạo tài khoản..." : "Tạo tài khoản";

    public ICommand RegisterCommand { get; }

    /// <summary>Đăng ký thành công; tham số là email vừa đăng ký. Mã thẻ máy chủ cấp (nếu có) ở <see cref="RegisteredUserCode"/>.</summary>
    public event Action<string>? Registered;

    /// <summary>
    /// Mã người dùng / mã thẻ thư viện của lần đăng ký thành công gần nhất (BR-26), để báo cho người dùng biết mã nào dùng ở quầy;
    /// khác số CCCD/thẻ SV họ vừa nhập. Null khi dịch vụ không trả mã (mock) hoặc chưa đăng ký.
    /// </summary>
    public string? RegisteredUserCode { get; private set; }

    /// <summary>Thông báo đăng ký thành công; có mã thẻ thì nêu rõ để người dùng không nhầm với số CCCD/thẻ SV vừa nhập (BR-26).</summary>
    public static string SuccessMessage(string? userCode) => string.IsNullOrWhiteSpace(userCode)
        ? "Đăng ký thành công! Vui lòng đăng nhập."
        : $"Đăng ký thành công! Mã thẻ thư viện của bạn là {userCode}. Vui lòng đăng nhập.";

    public void Reset()
    {
        FullName = string.Empty;
        Email = string.Empty;
        Phone = string.Empty;
        IdNumber = string.Empty;
        Password = string.Empty;
        ConfirmPassword = string.Empty;
        GeneralError = string.Empty;
    }

    protected override void OnBusyChanged() => OnPropertyChanged(nameof(RegisterButtonText));

    private bool Validate()
    {
        FullNameError = string.IsNullOrWhiteSpace(FullName) ? "Nhập họ tên." : string.Empty;
        EmailError = string.IsNullOrWhiteSpace(Email)
            ? "Nhập email."
            : FormValidation.IsValidEmail(Email) ? string.Empty : "Email không hợp lệ.";
        PhoneError = string.IsNullOrWhiteSpace(Phone) || FormValidation.IsValidPhone(Phone)
            ? string.Empty
            : "Số điện thoại gồm 9 đến 15 chữ số.";
        IdNumberError = string.IsNullOrWhiteSpace(IdNumber)
            ? "Nhập số CCCD hoặc mã thẻ sinh viên."
            : FormValidation.IsValidIdentityNumber(IdNumber) ? string.Empty : "Số CCCD/thẻ sinh viên chỉ gồm chữ và số.";
        PasswordError = string.IsNullOrEmpty(Password)
            ? "Nhập mật khẩu."
            : Password.Length < FormValidation.MinPasswordLength
                ? $"Mật khẩu tối thiểu {FormValidation.MinPasswordLength} ký tự."
                : string.Empty;
        ConfirmPasswordError = string.IsNullOrEmpty(ConfirmPassword)
            ? "Nhập lại mật khẩu."
            : ConfirmPassword == Password ? string.Empty : "Mật khẩu nhập lại không khớp.";

        return new[] { FullNameError, EmailError, PhoneError, IdNumberError, PasswordError, ConfirmPasswordError }
            .All(error => error.Length == 0);
    }

    private async Task RegisterAsync(object? parameter)
    {
        GeneralError = string.Empty;
        if (!Validate())
        {
            return;
        }

        IsBusy = true;
        try
        {
            var email = Email.Trim();
            var result = await _authService.RegisterAsync(
                new RegistrationRequest(FullName.Trim(), email, Phone.Trim(), IdNumber.Trim(), Password));
            if (result.Success)
            {
                Reset();
                RegisteredUserCode = result.UserCode;
                Registered?.Invoke(email);
            }
            else
            {
                GeneralError = result.ErrorMessage ?? "Đăng ký không thành công.";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
