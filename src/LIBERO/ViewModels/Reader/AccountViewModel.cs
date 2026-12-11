using System.Windows.Input;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Tài khoản của Độc giả (UC-03): xem thông tin, sửa họ tên / số điện thoại (email là định danh nên chỉ đọc) và đổi mật khẩu
/// (mật khẩu hiện tại bắt buộc, mật khẩu mới ≥ 8 ký tự, BR-27). Hiện kèm số sách đang mượn và nợ phạt để độc giả tự theo dõi.
/// </summary>
public sealed class AccountViewModel : AsyncPageViewModelBase
{
    private readonly IUserService _users;
    private readonly ILoanService _loans;
    private readonly ISessionContext _session;
    private readonly IToastService _toasts;

    private LibraryUser? _user;
    private string _fullName = string.Empty;
    private string _phone = string.Empty;
    private string _nameError = string.Empty;
    private string _phoneError = string.Empty;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _currentError = string.Empty;
    private string _newError = string.Empty;
    private string _confirmError = string.Empty;
    private int _activeLoans;
    private decimal _unpaidFines;

    public AccountViewModel(IUserService users, ILoanService loans, ISessionContext session, IToastService toasts)
    {
        _users = users;
        _loans = loans;
        _session = session;
        _toasts = toasts;
        SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync);
        ChangePasswordCommand = new AsyncRelayCommand(ChangePasswordAsync);
        ResetProfileCommand = new RelayCommand(_ => ResetProfile());
        StartLoad();
    }

    public ICommand SaveProfileCommand { get; }
    public ICommand ChangePasswordCommand { get; }
    public ICommand ResetProfileCommand { get; }

    /// <summary>Khóa nội bộ của người dùng (id số khi chạy API); dùng để gọi dịch vụ, không hiển thị.</summary>
    public string UserId => _user?.Id ?? _session.UserId;

    /// <summary>Mã người dùng / mã thẻ thư viện hiển thị ở dòng "Mã người dùng" (BR-26); thủ thư dùng mã này ở quầy mượn.</summary>
    public string UserCode => _user?.DisplayCode ?? string.Empty;

    /// <summary>Số CCCD / thẻ sinh viên khai lúc đăng ký; rỗng thì ẩn dòng tương ứng.</summary>
    public string IdentityNumber => _user?.IdentityNumber ?? string.Empty;

    public bool HasIdentityNumber => IdentityNumber.Length > 0;

    public string Email => _user?.Email ?? string.Empty;
    public string RoleName => _user?.RoleName ?? _session.RoleDisplayName;
    public string Initials => _user?.Initials ?? _session.Initials;
    public string DisplayName => _user?.FullName ?? _session.DisplayName;
    public string MemberSince => _user == null ? string.Empty : ReaderText.Date(_user.CreatedAt);
    public AccountStatus Status => _user?.Status ?? AccountStatus.Active;
    public string ActiveLoansText => _activeLoans.ToString();
    public string UnpaidFinesText => ReaderText.Money(_unpaidFines);

    public string FullName { get => _fullName; set { if (SetProperty(ref _fullName, value)) NameError = string.Empty; } }
    public string Phone { get => _phone; set { if (SetProperty(ref _phone, value)) PhoneError = string.Empty; } }
    public string NameError { get => _nameError; private set => SetProperty(ref _nameError, value); }
    public string PhoneError { get => _phoneError; private set => SetProperty(ref _phoneError, value); }

    public string CurrentPassword { get => _currentPassword; set { if (SetProperty(ref _currentPassword, value)) CurrentError = string.Empty; } }
    public string NewPassword { get => _newPassword; set { if (SetProperty(ref _newPassword, value)) NewError = string.Empty; } }
    public string ConfirmPassword { get => _confirmPassword; set { if (SetProperty(ref _confirmPassword, value)) ConfirmError = string.Empty; } }
    public string CurrentError { get => _currentError; private set => SetProperty(ref _currentError, value); }
    public string NewError { get => _newError; private set => SetProperty(ref _newError, value); }
    public string ConfirmError { get => _confirmError; private set => SetProperty(ref _confirmError, value); }

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var userTask = _users.GetUserAsync(_session.UserId, cancellationToken);
        var loansTask = _loans.GetLoansAsync(new LoanQuery(BorrowerId: _session.UserId, PageSize: 500), cancellationToken);
        await Task.WhenAll(userTask, loansTask);
        cancellationToken.ThrowIfCancellationRequested();
        _user = userTask.Result.ValueOrThrow();
        var loans = loansTask.Result.ValueOrThrow().Items;
        _activeLoans = loans.Count(l => l.Status is LoanStatus.Borrowing or LoanStatus.Overdue);
        _unpaidFines = loans.Where(l => l.HasUnpaidRecordedFine).Sum(l => l.Fine);
        ResetProfile();
        foreach (var name in new[] { nameof(UserId), nameof(UserCode), nameof(IdentityNumber), nameof(HasIdentityNumber), nameof(Email), nameof(RoleName), nameof(Initials), nameof(DisplayName), nameof(MemberSince), nameof(Status), nameof(ActiveLoansText), nameof(UnpaidFinesText) })
        {
            OnPropertyChanged(name);
        }
    }

    private void ResetProfile()
    {
        FullName = _user?.FullName ?? string.Empty;
        Phone = _user?.Phone ?? string.Empty;
        NameError = PhoneError = string.Empty;
    }

    private async Task SaveProfileAsync(object? parameter)
    {
        NameError = string.IsNullOrWhiteSpace(_fullName) ? "Nhập họ tên." : string.Empty;
        PhoneError = string.IsNullOrWhiteSpace(_phone) || FormValidation.IsValidPhone(_phone) ? string.Empty : "Số điện thoại gồm 9 đến 12 chữ số.";
        if (NameError.Length > 0 || PhoneError.Length > 0)
        {
            return;
        }

        var result = await _users.UpdateProfileAsync(_session.UserId, _fullName, _phone);
        if (!result.Success)
        {
            _toasts.Show(result.Message ?? "Không thể cập nhật hồ sơ.", ToastKind.Danger, "Hồ sơ");
            return;
        }

        _user = result.Value;
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(Initials));
        _toasts.Show(result.Message ?? "Đã cập nhật hồ sơ.", ToastKind.Success, "Hồ sơ");
    }

    private async Task ChangePasswordAsync(object? parameter)
    {
        CurrentError = _currentPassword.Length == 0 ? "Nhập mật khẩu hiện tại." : string.Empty;
        NewError = _newPassword.Length < FormValidation.MinPasswordLength ? $"Mật khẩu mới tối thiểu {FormValidation.MinPasswordLength} ký tự." : string.Empty;
        ConfirmError = _confirmPassword == _newPassword ? string.Empty : "Mật khẩu xác nhận không khớp.";
        if (CurrentError.Length > 0 || NewError.Length > 0 || ConfirmError.Length > 0)
        {
            return;
        }

        var result = await _users.ChangePasswordAsync(_session.UserId, _currentPassword, _newPassword);
        if (!result.Success)
        {
            if (result.Message?.Contains("hiện tại") == true) CurrentError = result.Message;
            else NewError = result.Message ?? "Không thể đổi mật khẩu.";
            return;
        }

        CurrentPassword = NewPassword = ConfirmPassword = string.Empty;
        _toasts.Show(result.Message ?? "Đã đổi mật khẩu.", ToastKind.Success, "Mật khẩu");
    }
}
