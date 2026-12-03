using System.Windows.Input;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Dialogs;

/// <summary>
/// Thêm / sửa người dùng (BR-33, BR-34). Kiểm tra tại ô nhập trước; các luật cần dữ liệu (email trùng, đổi vai trò bị chặn)
/// do IUserService quyết định và hiện lại ngay trong hộp thoại. Thành công thì đóng với kết quả true và đặt <see cref="Saved"/>.
/// </summary>
public sealed class UserEditorDialogViewModel : DialogViewModelBase
{
    private static readonly IReadOnlyList<FilterOption<UserRole>> RoleOptions = new[]
    {
        new FilterOption<UserRole>("Độc giả (Reader)", UserRole.Reader),
        new FilterOption<UserRole>("Thủ thư (Librarian)", UserRole.Librarian),
        new FilterOption<UserRole>("Quản trị viên (Admin)", UserRole.Admin)
    };

    private readonly IUserService _users;
    private readonly LibraryUser? _editing;
    private readonly bool _isSelf;

    private string _fullName;
    private string _email;
    private string _phone;
    private string _tempPassword = string.Empty;
    private bool _sendActivation = true;
    private FilterOption<UserRole> _selectedRole;
    private string _nameError = string.Empty;
    private string _emailError = string.Empty;
    private string _phoneError = string.Empty;
    private string _passwordError = string.Empty;
    private string _formError = string.Empty;
    private bool _isBusy;

    public UserEditorDialogViewModel(IUserService users, LibraryUser? editing, string currentUserId)
        : base(editing == null ? "Thêm người dùng" : "Chỉnh sửa người dùng")
    {
        _users = users;
        _editing = editing;
        _isSelf = editing != null && string.Equals(editing.Id, currentUserId, StringComparison.OrdinalIgnoreCase);
        _fullName = editing?.FullName ?? string.Empty;
        _email = editing?.Email ?? string.Empty;
        _phone = editing?.Phone ?? string.Empty;
        _selectedRole = RoleOptions.First(r => r.Value == (editing?.Role ?? UserRole.Reader));

        SaveCommand = new AsyncRelayCommand(SaveAsync, _ => !_isBusy);
        CancelCommand = new RelayCommand(_ => Close(false));
    }

    public bool IsCreate => _editing == null;

    public IReadOnlyList<FilterOption<UserRole>> Roles => RoleOptions;

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    public string SaveText => IsCreate ? "Tạo tài khoản" : "Lưu thay đổi";

    /// <summary>Tài khoản vừa lưu (null cho tới khi lưu thành công).</summary>
    public LibraryUser? Saved { get; private set; }

    public string? SavedMessage { get; private set; }

    /// <summary>Không cho đổi vai trò của chính tài khoản đang đăng nhập (tránh tự mất quyền quản trị).</summary>
    public bool CanChangeRole => !_isSelf;

    public string RoleHint => _isSelf ? "Không thể tự đổi vai trò của tài khoản đang đăng nhập." : string.Empty;

    public string FullName { get => _fullName; set { if (SetProperty(ref _fullName, value)) NameError = string.Empty; } }

    public string Email { get => _email; set { if (SetProperty(ref _email, value)) EmailError = string.Empty; } }

    public string Phone { get => _phone; set { if (SetProperty(ref _phone, value)) PhoneError = string.Empty; } }

    public string TempPassword { get => _tempPassword; set { if (SetProperty(ref _tempPassword, value)) PasswordError = string.Empty; } }

    public bool SendActivation { get => _sendActivation; set => SetProperty(ref _sendActivation, value); }

    public FilterOption<UserRole> SelectedRole
    {
        get => _selectedRole;
        set { if (value != null) SetProperty(ref _selectedRole, value); }
    }

    public string NameError { get => _nameError; private set => SetProperty(ref _nameError, value); }

    public string EmailError { get => _emailError; private set => SetProperty(ref _emailError, value); }

    public string PhoneError { get => _phoneError; private set => SetProperty(ref _phoneError, value); }

    public string PasswordError { get => _passwordError; private set => SetProperty(ref _passwordError, value); }

    public string FormError
    {
        get => _formError;
        private set
        {
            if (SetProperty(ref _formError, value))
            {
                OnPropertyChanged(nameof(HasFormError));
            }
        }
    }

    public bool HasFormError => _formError.Length > 0;

    private bool Validate()
    {
        NameError = string.IsNullOrWhiteSpace(_fullName) ? "Nhập họ tên." : string.Empty;
        EmailError = FormValidation.IsValidEmail(_email) ? string.Empty : "Email không hợp lệ.";
        PhoneError = string.IsNullOrWhiteSpace(_phone) || FormValidation.IsValidPhone(_phone) ? string.Empty : "Số điện thoại gồm 9 đến 12 chữ số.";
        PasswordError = !IsCreate || _tempPassword.Length >= FormValidation.MinPasswordLength ? string.Empty : "Mật khẩu tạm thời tối thiểu 8 ký tự.";
        return NameError.Length == 0 && EmailError.Length == 0 && PhoneError.Length == 0 && PasswordError.Length == 0;
    }

    private async Task SaveAsync(object? parameter)
    {
        FormError = string.Empty;
        if (!Validate())
        {
            FormError = "Vui lòng kiểm tra lại biểu mẫu.";
            return;
        }

        _isBusy = true;
        try
        {
            var draft = new UserDraft(_fullName, _email, _selectedRole.Value, _phone, IsCreate ? _tempPassword : null, _sendActivation);
            var result = _editing == null
                ? await _users.CreateAsync(draft)
                : await _users.UpdateAsync(_editing.Id, draft);

            if (!result.Success)
            {
                var message = result.Message ?? "Không thể lưu người dùng.";
                if (message.StartsWith("Email", StringComparison.Ordinal))
                {
                    EmailError = message;
                }
                else
                {
                    FormError = message;
                }

                return;
            }

            Saved = result.Value;
            SavedMessage = result.Message;
            Close(true);
        }
        finally
        {
            _isBusy = false;
        }
    }
}
