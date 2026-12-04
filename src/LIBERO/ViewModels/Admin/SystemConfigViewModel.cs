using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Admin;

/// <summary>
/// Cấu hình & Audit log (BR-35, BR-36), 3 tab: Tham số nghiệp vụ, Email SMTP, Audit log.
/// Tham số mới chỉ áp dụng cho giao dịch tạo sau đó (không hồi tố). Audit log chỉ đọc. Mật khẩu SMTP không bao giờ hiển
/// thị lại: để nguyên "********" nghĩa là giữ mật khẩu cũ.
/// </summary>
public sealed class SystemConfigViewModel : AsyncPageViewModelBase
{
    public const string PasswordMask = "********";

    private static readonly IReadOnlyList<FilterOption<AuditCategory?>> CategoryFilters = new[]
    {
        new FilterOption<AuditCategory?>("Mọi nhóm", null),
        new FilterOption<AuditCategory?>("Tài khoản", AuditCategory.Account),
        new FilterOption<AuditCategory?>("Cấu hình", AuditCategory.Config),
        new FilterOption<AuditCategory?>("Mượn trả & phạt", AuditCategory.Borrowing),
        new FilterOption<AuditCategory?>("Kho sách", AuditCategory.Inventory),
        new FilterOption<AuditCategory?>("Đặt giữ", AuditCategory.Reservation),
        new FilterOption<AuditCategory?>("Bảo mật", AuditCategory.Security)
    };

    private static readonly IReadOnlyList<FilterOption<bool?>> ResultFilters = new[]
    {
        new FilterOption<bool?>("Mọi kết quả", null),
        new FilterOption<bool?>("Thành công", true),
        new FilterOption<bool?>("Thất bại", false)
    };

    private readonly ISystemSettingsService _settings;
    private readonly IAuditLogService _audit;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;

    private int _tabIndex;
    private SystemSettings _draft = new();
    private string _smtpPassword = string.Empty;
    private string _testRecipient = string.Empty;
    private string _businessError = string.Empty;
    private string _smtpError = string.Empty;
    private bool _isSaving;

    private string _keyword = string.Empty;
    private FilterOption<AuditCategory?> _category = CategoryFilters[0];
    private FilterOption<bool?> _result = ResultFilters[0];
    private int _currentPage = 1;
    private int _pageSize = 10;
    private int _totalCount;

    public SystemConfigViewModel(ISystemSettingsService settings, IAuditLogService audit, IDialogService dialogs, IToastService toasts, int initialTab = 0)
    {
        _settings = settings;
        _audit = audit;
        _dialogs = dialogs;
        _toasts = toasts;
        _tabIndex = Math.Clamp(initialTab, 0, 2);
        SaveBusinessCommand = new AsyncRelayCommand(_ => SaveBusinessAsync(), _ => !_isSaving);
        ResetBusinessCommand = new AsyncRelayCommand(_ => ResetBusinessAsync(), _ => !_isSaving);
        SaveSmtpCommand = new AsyncRelayCommand(_ => SaveSmtpAsync(), _ => !_isSaving);
        TestEmailCommand = new AsyncRelayCommand(_ => TestEmailAsync(), _ => !_isSaving);
        ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
        StartLoad();
    }

    public override string SearchPlaceholder => "Tìm trong nhật ký: người thực hiện, hành động, đối tượng...";
    public override bool CanSearch => _tabIndex == 2;
    public override string InitialSearchText => _keyword;
    public override void ApplySearch(string text) => SetKeyword(text, false);

    public ICommand SaveBusinessCommand { get; }
    public ICommand ResetBusinessCommand { get; }
    public ICommand SaveSmtpCommand { get; }
    public ICommand TestEmailCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    public ObservableCollection<AuditRowViewModel> AuditRows { get; } = new();
    public IReadOnlyList<FilterOption<AuditCategory?>> Categories => CategoryFilters;
    public IReadOnlyList<FilterOption<bool?>> Results => ResultFilters;

    public int TabIndex
    {
        get => _tabIndex;
        set
        {
            if (SetProperty(ref _tabIndex, value))
            {
                OnPropertyChanged(nameof(IsBusinessTab));
                OnPropertyChanged(nameof(IsSmtpTab));
                OnPropertyChanged(nameof(IsAuditTab));
                OnPropertyChanged(nameof(CanSearch));
                if (value == 2) StartLoad();
            }
        }
    }

    public bool IsBusinessTab => _tabIndex == 0;
    public bool IsSmtpTab => _tabIndex == 1;
    public bool IsAuditTab => _tabIndex == 2;

    // ---- Tham số nghiệp vụ (ô nhập là chuỗi để báo lỗi định dạng thay vì tự làm tròn)
    public string MaxLoansText { get; set; } = string.Empty;
    public string LoanDaysText { get; set; } = string.Empty;
    public string FineRateText { get; set; } = string.Empty;
    public string HoldHoursText { get; set; } = string.Empty;
    public string OpeningHours { get; set; } = string.Empty;

    public string BusinessError { get => _businessError; private set { if (SetProperty(ref _businessError, value)) OnPropertyChanged(nameof(HasBusinessError)); } }
    public bool HasBusinessError => _businessError.Length > 0;
    public string RangeHint => $"MaxBooks {SystemSettingsRules.MaxLoansMin}–{SystemSettingsRules.MaxLoansMax} · LoanDays {SystemSettingsRules.LoanDaysMin}–{SystemSettingsRules.LoanDaysMax} · ReserveHours {SystemSettingsRules.HoldHoursMin}–{SystemSettingsRules.HoldHoursMax}";

    // ---- SMTP
    public bool SmtpEnabled { get => _draft.SmtpEnabled; set { _draft.SmtpEnabled = value; OnPropertyChanged(); } }
    public string SmtpHost { get => _draft.SmtpHost; set { _draft.SmtpHost = value; OnPropertyChanged(); } }
    public string SmtpPortText { get; set; } = string.Empty;
    public bool SmtpUseSsl { get => _draft.SmtpUseSsl; set { _draft.SmtpUseSsl = value; OnPropertyChanged(); } }
    public string SmtpUser { get => _draft.SmtpUser; set { _draft.SmtpUser = value; OnPropertyChanged(); } }
    public string SmtpPassword { get => _smtpPassword; set => SetProperty(ref _smtpPassword, value); }
    public string SmtpSenderName { get => _draft.SmtpSenderName; set { _draft.SmtpSenderName = value; OnPropertyChanged(); } }
    public string TestRecipient { get => _testRecipient; set => SetProperty(ref _testRecipient, value); }
    public string SmtpError { get => _smtpError; private set { if (SetProperty(ref _smtpError, value)) OnPropertyChanged(nameof(HasSmtpError)); } }
    public bool HasSmtpError => _smtpError.Length > 0;

    // ---- Audit
    public string Keyword { get => _keyword; set => SetKeyword(value, true); }

    public FilterOption<AuditCategory?> SelectedCategory
    {
        get => _category;
        set { if (value != null && SetProperty(ref _category, value)) ResetPageAndReload(); }
    }

    public FilterOption<bool?> SelectedResult
    {
        get => _result;
        set { if (value != null && SetProperty(ref _result, value)) ResetPageAndReload(); }
    }

    public int CurrentPage
    {
        get => _currentPage;
        set { if (SetProperty(ref _currentPage, value)) StartLoad(); }
    }

    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (SetProperty(ref _pageSize, value))
            {
                _currentPage = 1;
                OnPropertyChanged(nameof(CurrentPage));
                StartLoad();
            }
        }
    }

    public int TotalCount
    {
        get => _totalCount;
        private set { if (SetProperty(ref _totalCount, value)) OnPropertyChanged(nameof(ResultText)); }
    }

    public string ResultText => $"{TotalCount} dòng nhật ký";
    public bool IsAuditEmpty => !IsLoading && !HasError && AuditRows.Count == 0;
    public string AuditNotice => "Nhật ký chỉ đọc: không thể sửa hoặc xóa (BR-36). Dữ liệu hiện là dữ liệu mẫu trong bộ nhớ, sẽ mất khi đóng ứng dụng.";

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsAuditEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var settingsTask = _settings.GetAsync(cancellationToken);
        var auditTask = _audit.GetEntriesAsync(new AuditQuery(_keyword, _category.Value, _result.Value, _currentPage, _pageSize), cancellationToken);
        await Task.WhenAll(settingsTask, auditTask);
        cancellationToken.ThrowIfCancellationRequested();

        // Chỉ nạp lại ô nhập khi chưa có chỉnh sửa dở (lần tải đầu); đổi trang Audit không làm mất thay đổi chưa lưu.
        if (MaxLoansText.Length == 0)
        {
            LoadDraft(settingsTask.Result.ValueOrThrow());
        }

        var page = auditTask.Result.ValueOrThrow();
        AuditRows.Clear();
        foreach (var entry in page.Items) AuditRows.Add(new AuditRowViewModel(entry));
        TotalCount = page.TotalCount;
        if (_currentPage != page.Page)
        {
            _currentPage = page.Page;
            OnPropertyChanged(nameof(CurrentPage));
        }

        OnPropertyChanged(nameof(IsAuditEmpty));
    }

    private void LoadDraft(SystemSettings source)
    {
        _draft = source.Clone();
        MaxLoansText = source.MaxActiveLoans.ToString();
        LoanDaysText = source.LoanDays.ToString();
        FineRateText = ((long)source.FinePerDay).ToString();
        HoldHoursText = source.ReservationHoldHours.ToString();
        OpeningHours = source.OpeningHours;
        SmtpPortText = source.SmtpPort.ToString();
        _smtpPassword = source.SmtpPassword.Length > 0 ? PasswordMask : string.Empty;
        foreach (var name in new[]
        {
            nameof(MaxLoansText), nameof(LoanDaysText), nameof(FineRateText), nameof(HoldHoursText), nameof(OpeningHours), nameof(SmtpEnabled),
            nameof(SmtpHost), nameof(SmtpPortText), nameof(SmtpUseSsl), nameof(SmtpUser), nameof(SmtpPassword), nameof(SmtpSenderName)
        })
        {
            OnPropertyChanged(name);
        }
    }

    private bool TryReadBusiness(out SystemSettings settings)
    {
        settings = _draft.Clone();
        if (!int.TryParse(MaxLoansText.Trim(), out var max) || !int.TryParse(LoanDaysText.Trim(), out var days)
            || !int.TryParse(HoldHoursText.Trim(), out var hold) || !decimal.TryParse(FineRateText.Replace(".", string.Empty).Replace(",", string.Empty).Trim(), out var fine))
        {
            BusinessError = "Mỗi tham số phải là một số nguyên hợp lệ.";
            return false;
        }

        settings.MaxActiveLoans = max;
        settings.LoanDays = days;
        settings.ReservationHoldHours = hold;
        settings.FinePerDay = fine;
        settings.OpeningHours = OpeningHours;
        return true;
    }

    private async Task SaveBusinessAsync()
    {
        BusinessError = string.Empty;
        if (!TryReadBusiness(out var settings)) return;
        _isSaving = true;
        try
        {
            var result = await _settings.SaveBusinessAsync(settings);
            if (!result.Success)
            {
                BusinessError = result.Message ?? "Không thể lưu cấu hình.";
                return;
            }

            _draft = settings;
            _toasts.Show(result.Message ?? "Đã lưu tham số nghiệp vụ.", ToastKind.Success, "Cấu hình hệ thống");
            StartLoad();
        }
        finally
        {
            _isSaving = false;
        }
    }

    private async Task ResetBusinessAsync()
    {
        if (!await _dialogs.ConfirmAsync("Khôi phục mặc định", "Đưa các tham số nghiệp vụ về giá trị mặc định (5 cuốn, 14 ngày, 5.000 ₫/ngày, giữ 72 giờ)? Thay đổi chỉ áp dụng cho giao dịch mới.", "Khôi phục"))
        {
            return;
        }

        var defaults = new SystemSettings();
        var loaded = await _settings.GetAsync();
        if (!loaded.Success)
        {
            _toasts.Show(loaded.Message ?? "Không tải được cấu hình hiện tại.", ToastKind.Danger, "Cấu hình hệ thống");
            return;
        }

        var current = loaded.Value!;
        current.MaxActiveLoans = defaults.MaxActiveLoans;
        current.LoanDays = defaults.LoanDays;
        current.FinePerDay = defaults.FinePerDay;
        current.ReservationHoldHours = defaults.ReservationHoldHours;
        var result = await _settings.SaveBusinessAsync(current);
        _toasts.Show(result.Message ?? (result.Success ? "Đã khôi phục mặc định." : "Không thể khôi phục."), result.Success ? ToastKind.Success : ToastKind.Warning, "Cấu hình hệ thống");
        MaxLoansText = string.Empty;
        BusinessError = string.Empty;
        StartLoad();
    }

    private bool TryReadSmtp(out SystemSettings settings)
    {
        settings = _draft.Clone();
        if (!int.TryParse(SmtpPortText.Trim(), out var port))
        {
            SmtpError = "Cổng SMTP phải là số nguyên.";
            return false;
        }

        settings.SmtpPort = port;
        settings.SmtpPassword = _smtpPassword;
        return true;
    }

    private async Task SaveSmtpAsync()
    {
        SmtpError = string.Empty;
        if (!TryReadSmtp(out var settings)) return;
        var result = await _settings.SaveSmtpAsync(settings);
        if (!result.Success)
        {
            SmtpError = result.Message ?? "Không thể lưu cấu hình SMTP.";
            return;
        }

        _toasts.Show(result.Message ?? "Đã lưu cấu hình SMTP.", ToastKind.Success, "Email SMTP");
        SmtpPassword = _smtpPassword.Length > 0 ? PasswordMask : string.Empty;
    }

    private async Task TestEmailAsync()
    {
        SmtpError = string.Empty;
        if (!TryReadSmtp(out var settings)) return;
        var result = await _settings.SendTestEmailAsync(settings, _testRecipient);
        if (!result.Success)
        {
            SmtpError = result.Message ?? "Không gửi được email thử.";
            return;
        }

        _toasts.Show(result.Message ?? "Đã gửi email thử (mô phỏng).", ToastKind.Success, "Email SMTP");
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

    private void ResetPageAndReload()
    {
        _currentPage = 1;
        OnPropertyChanged(nameof(CurrentPage));
        StartLoad();
    }

    private void ClearFilters()
    {
        _keyword = string.Empty;
        _category = CategoryFilters[0];
        _result = ResultFilters[0];
        OnPropertyChanged(nameof(Keyword));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(SelectedResult));
        PushSearchText(string.Empty);
        ResetPageAndReload();
    }
}
