using System.Windows.Input;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Dialogs;

/// <summary>
/// Hộp thoại "Hồ sơ cá nhân" của Thủ thư và Quản trị viên (prototype: pfm). Sửa họ tên; đổi mật khẩu là tùy chọn
/// nhưng nếu nhập thì bắt buộc có mật khẩu hiện tại và mật khẩu mới ≥ 8 ký tự (BR-27, giống màn Tài khoản của Độc giả).
/// Email là định danh nên chỉ đọc. Mọi thay đổi đi qua IUserService.
/// </summary>
public sealed class StaffProfileDialogViewModel : DialogViewModelBase
{
    private readonly LibraryUser _user;
    private readonly IUserService _users;
    private readonly IToastService _toasts;

    private string _fullName;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _nameError = string.Empty;
    private string _currentError = string.Empty;
    private string _newError = string.Empty;

    public StaffProfileDialogViewModel(LibraryUser user, IUserService users, IToastService toasts)
        : base("Hồ sơ cá nhân")
    {
        _user = user;
        _users = users;
        _toasts = toasts;
        _fullName = user.FullName;
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new RelayCommand(_ => Close(false));
    }

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    public string Initials => _user.Initials;

    public string DisplayName => _user.FullName;

    public string RoleName => _user.RoleName;

    /// <summary>Mã người dùng do máy chủ cấp (NV…/AD…), không phải id nội bộ của API.</summary>
    public string UserCode => _user.DisplayCode;

    public string Email => _user.Email;

    public string FullName
    {
        get => _fullName;
        set
        {
            if (SetProperty(ref _fullName, value))
            {
                NameError = string.Empty;
            }
        }
    }

    public string CurrentPassword
    {
        get => _currentPassword;
        set
        {
            if (SetProperty(ref _currentPassword, value))
            {
                CurrentError = string.Empty;
            }
        }
    }

    public string NewPassword
    {
        get => _newPassword;
        set
        {
            if (SetProperty(ref _newPassword, value))
            {
                NewError = string.Empty;
            }
        }
    }

    public string NameError
    {
        get => _nameError;
        private set => SetProperty(ref _nameError, value);
    }

    public string CurrentError
    {
        get => _currentError;
        private set => SetProperty(ref _currentError, value);
    }

    public string NewError
    {
        get => _newError;
        private set => SetProperty(ref _newError, value);
    }

    private async Task SaveAsync(object? parameter)
    {
        var wantsPassword = _currentPassword.Length > 0 || _newPassword.Length > 0;

        NameError = string.IsNullOrWhiteSpace(_fullName) ? "Nhập họ tên." : string.Empty;
        CurrentError = wantsPassword && _currentPassword.Length == 0 ? "Nhập mật khẩu hiện tại." : string.Empty;
        NewError = wantsPassword && _newPassword.Length < FormValidation.MinPasswordLength
            ? $"Mật khẩu mới tối thiểu {FormValidation.MinPasswordLength} ký tự."
            : string.Empty;
        if (NameError.Length > 0 || CurrentError.Length > 0 || NewError.Length > 0)
        {
            return;
        }

        if (!string.Equals(_fullName.Trim(), _user.FullName, StringComparison.Ordinal))
        {
            var profile = await _users.UpdateProfileAsync(_user.Id, _fullName.Trim(), _user.Phone);
            if (!profile.Success)
            {
                _toasts.Show(profile.Message ?? "Không thể cập nhật hồ sơ.", ToastKind.Danger, "Hồ sơ");
                return;
            }
        }

        if (wantsPassword)
        {
            var password = await _users.ChangePasswordAsync(_user.Id, _currentPassword, _newPassword);
            if (!password.Success)
            {
                if (password.Message?.Contains("hiện tại") == true)
                {
                    CurrentError = password.Message;
                }
                else
                {
                    NewError = password.Message ?? "Không thể đổi mật khẩu.";
                }

                return;
            }
        }

        _toasts.Show("Đã lưu hồ sơ.", ToastKind.Success, "Hồ sơ");
        Close(true);
    }
}
