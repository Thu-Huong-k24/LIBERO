using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Dialogs;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Admin;

/// <summary>
/// Quản lý người dùng (UC-18..UC-21, BR-26..BR-34): tìm kiếm, lọc vai trò / trạng thái, phân trang, thêm, sửa (gồm đổi vai trò),
/// khóa (bắt buộc lý do, không tự khóa) và mở khóa. Luật nghiệp vụ nằm ở IUserService; ViewModel chỉ điều phối hộp thoại.
/// </summary>
public sealed class UserManagementViewModel : PagedPageViewModelBase
{
    private static readonly IReadOnlyList<FilterOption<UserRole?>> RoleFilters = new[]
    {
        new FilterOption<UserRole?>("Tất cả vai trò", null),
        new FilterOption<UserRole?>("Độc giả", UserRole.Reader),
        new FilterOption<UserRole?>("Thủ thư", UserRole.Librarian),
        new FilterOption<UserRole?>("Quản trị viên", UserRole.Admin)
    };

    private static readonly IReadOnlyList<FilterOption<AccountStatus?>> StatusFilters = new[]
    {
        new FilterOption<AccountStatus?>("Mọi trạng thái", null),
        new FilterOption<AccountStatus?>("Hoạt động", AccountStatus.Active),
        new FilterOption<AccountStatus?>("Đã khóa", AccountStatus.Locked)
    };

    private readonly IUserService _users;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;
    private readonly ISessionContext _session;

    private string _keyword = string.Empty;
    private FilterOption<UserRole?> _role = RoleFilters[0];
    private FilterOption<AccountStatus?> _status = StatusFilters[0];
    private UserSummary _summary = new(0, 0);

    public UserManagementViewModel(IUserService users, IDialogService dialogs, IToastService toasts, ISessionContext session)
        : base(pageSize: 8)
    {
        _users = users;
        _dialogs = dialogs;
        _toasts = toasts;
        _session = session;
        AddCommand = new AsyncRelayCommand(_ => EditAsync(null));
        EditCommand = new AsyncRelayCommand(p => p is UserRowViewModel row ? EditAsync(row.User) : Task.CompletedTask);
        ToggleLockCommand = new AsyncRelayCommand(p => p is UserRowViewModel row ? ToggleLockAsync(row) : Task.CompletedTask);
        ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
        StartLoad();
    }

    public override string SearchPlaceholder => "Tìm người dùng: tên, email, mã...";
    public override bool CanSearch => true;
    public override string InitialSearchText => _keyword;
    public override void ApplySearch(string text) => SetKeyword(text, false);

    public ObservableCollection<UserRowViewModel> Rows { get; } = new();
    public IReadOnlyList<FilterOption<UserRole?>> Roles => RoleFilters;
    public IReadOnlyList<FilterOption<AccountStatus?>> Statuses => StatusFilters;

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand ToggleLockCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    public string Keyword { get => _keyword; set => SetKeyword(value, true); }

    public FilterOption<UserRole?> SelectedRole
    {
        get => _role;
        set { if (value != null && SetProperty(ref _role, value)) ResetPageAndReload(); }
    }

    public FilterOption<AccountStatus?> SelectedStatus
    {
        get => _status;
        set { if (value != null && SetProperty(ref _status, value)) ResetPageAndReload(); }
    }

    public override string ResultText => $"{TotalCount} người dùng";
    public string TotalUsersText => _summary.TotalUsers.ToString("N0");
    public string LockedUsersText => _summary.LockedUsers.ToString("N0");
    public bool IsEmpty => !IsLoading && !HasError && Rows.Count == 0;

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var summaryTask = _users.GetSummaryAsync(cancellationToken);
        var pageTask = _users.GetUsersAsync(new UserQuery(_keyword, _role.Value, _status.Value, CurrentPageValue, PageSizeValue), cancellationToken);
        await Task.WhenAll(summaryTask, pageTask);
        cancellationToken.ThrowIfCancellationRequested();
        _summary = summaryTask.Result.ValueOrThrow();
        var result = pageTask.Result.ValueOrThrow();
        Rows.Clear();
        foreach (var user in result.Items)
        {
            Rows.Add(new UserRowViewModel(user, string.Equals(user.Id, _session.UserId, StringComparison.OrdinalIgnoreCase)));
        }

        ApplyPageResult(result.Page, result.TotalCount);

        OnPropertyChanged(nameof(TotalUsersText));
        OnPropertyChanged(nameof(LockedUsersText));
    }

    private async Task EditAsync(LibraryUser? user)
    {
        var dialog = new UserEditorDialogViewModel(_users, user, _session.UserId);
        var previousRole = user?.Role;
        if (!await _dialogs.ShowAsync(dialog) || dialog.Saved == null)
        {
            return;
        }

        if (previousRole != null && previousRole != dialog.Saved.Role)
        {
            _toasts.Show($"Đã đổi vai trò của {dialog.Saved.FullName} và ghi vào nhật ký kiểm toán.", ToastKind.Success, "Đổi vai trò");
        }
        else
        {
            _toasts.Show(dialog.SavedMessage ?? "Đã lưu người dùng.", ToastKind.Success, user == null ? "Thêm người dùng" : "Cập nhật người dùng");
        }

        StartLoad();
    }

    private async Task ToggleLockAsync(UserRowViewModel row)
    {
        if (row.IsLocked)
        {
            var confirmed = await _dialogs.ConfirmAsync("Mở khóa tài khoản", $"Mở khóa cho {row.FullName}? Lý do khóa trước đó: {row.User.LockReason}", "Mở khóa");
            if (!confirmed) return;
            var unlocked = await _users.UnlockAsync(row.Id);
            _toasts.Show(unlocked.Message ?? (unlocked.Success ? "Đã mở khóa." : "Không thể mở khóa."), unlocked.Success ? ToastKind.Success : ToastKind.Danger, "Mở khóa tài khoản");
        }
        else
        {
            var dialog = new LockReasonDialogViewModel(row.FullName);
            if (!await _dialogs.ShowAsync(dialog)) return;
            var locked = await _users.LockAsync(row.Id, dialog.Reason.Trim());
            _toasts.Show(locked.Message ?? (locked.Success ? "Đã khóa tài khoản." : "Không thể khóa tài khoản."), locked.Success ? ToastKind.Success : ToastKind.Danger, "Khóa tài khoản");
        }

        StartLoad();
    }

    private void SetKeyword(string? value, bool push)
    {
        value ??= string.Empty;
        if (_keyword == value) return;
        _keyword = value;
        OnPropertyChanged(nameof(Keyword));
        if (push) PushSearchText(value);
        ResetPageAndReload();
    }

    private void ClearFilters()
    {
        _keyword = string.Empty;
        _role = RoleFilters[0];
        _status = StatusFilters[0];
        OnPropertyChanged(nameof(Keyword));
        OnPropertyChanged(nameof(SelectedRole));
        OnPropertyChanged(nameof(SelectedStatus));
        PushSearchText(string.Empty);
        ResetPageAndReload();
    }
}
