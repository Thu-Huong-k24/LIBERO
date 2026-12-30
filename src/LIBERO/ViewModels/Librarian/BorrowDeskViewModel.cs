using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Reader;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Tab "Mượn sách" của quầy (UC-10): kiểm tra thẻ độc giả theo BR-07, quét từng cuốn (kiểm tra tồn kho và hạn mức),
/// xác nhận để lập phiếu mượn 14 ngày. Việc kiểm tra điều kiện và ghi dữ liệu do ILoanService thực hiện.
/// Quét MÃ VẠCH của từng bản sao (BR-19); ISBN/mã đầu sách bị từ chối vì không xác định được bản sao nào.
/// </summary>
public sealed class BorrowDeskViewModel : ViewModelBase
{
    private readonly IClock _clock;
    private readonly ILoanService _loans;
    private readonly IToastService _toasts;
    private readonly IDialogService? _dialogs;

    private string _memberCode = string.Empty;
    private string _bookCode = string.Empty;
    private string _filterText = string.Empty;
    private BorrowEligibility? _eligibility;
    private bool _isBusy;

    public BorrowDeskViewModel(ILoanService loans, IToastService toasts, IDialogService? dialogs = null, IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _loans = loans;
        _toasts = toasts;
        _dialogs = dialogs;
        CollectDebtCommand = new AsyncRelayCommand(CollectDebtAsync, _ => HasDebt && !_isBusy);

        VerifyMemberCommand = new AsyncRelayCommand(VerifyMemberAsync, _ => !_isBusy);
        AddBookCommand = new AsyncRelayCommand(AddBookAsync, _ => !_isBusy);
        RemoveBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is ScannedCopy copy && Cart.Remove(copy))
            {
                RaiseCartChanged();
            }
        });
        ClearCartCommand = new RelayCommand(_ => ClearCart());
        ConfirmCommand = new AsyncRelayCommand(ConfirmAsync, _ => CanConfirm);
        CancelCommand = new RelayCommand(_ => Reset());
        Cart.CollectionChanged += (_, _) => RaiseCartChanged();
    }

    public ObservableCollection<ScannedCopy> Cart { get; } = new();

    public ObservableCollection<ScannedCopy> VisibleCart { get; } = new();

    public string FilterText => _filterText;

    public void ApplyFilter(string? text)
    {
        text ??= string.Empty;
        if (_filterText == text) return;
        _filterText = text;
        RefreshVisibleCart();
    }

    public ICommand VerifyMemberCommand { get; }
    public ICommand AddBookCommand { get; }
    public ICommand RemoveBookCommand { get; }
    public ICommand ClearCartCommand { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }

    public string MemberCode
    {
        get => _memberCode;
        set
        {
            if (SetProperty(ref _memberCode, value) && _eligibility != null)
            {
                // Đổi mã thẻ thì phải kiểm tra lại và bỏ sách đã quét của độc giả cũ
                Eligibility = null;
                Cart.Clear();
            }
        }
    }

    public string BookCode
    {
        get => _bookCode;
        set => SetProperty(ref _bookCode, value);
    }

    public BorrowEligibility? Eligibility
    {
        get => _eligibility;
        private set
        {
            if (SetProperty(ref _eligibility, value))
            {
                OnPropertyChanged(nameof(HasMember));
                OnPropertyChanged(nameof(IsEligible));
                OnPropertyChanged(nameof(HasIneligibleReason));
                OnPropertyChanged(nameof(MemberName));
                OnPropertyChanged(nameof(MemberInitials));
                OnPropertyChanged(nameof(MemberInfo));
                OnPropertyChanged(nameof(DebtText));
                OnPropertyChanged(nameof(HasDebt));
                OnPropertyChanged(nameof(IneligibleReason));
                RaiseCartChanged();
            }
        }
    }

    public bool HasMember => _eligibility?.Member != null;

    public bool IsEligible => _eligibility?.IsEligible == true;

    /// <summary>Có độc giả nhưng không đủ điều kiện, hoặc mã không tồn tại: hiện lý do và khóa nút xác nhận (UC-10, 2a).</summary>
    public bool HasIneligibleReason => _eligibility != null && !_eligibility.IsEligible;

    public string IneligibleReason => _eligibility?.Reason ?? string.Empty;

    public string MemberName => _eligibility?.Member?.FullName ?? string.Empty;

    public string MemberInitials => _eligibility?.Member?.Initials ?? "?";

    public string MemberInfo => _eligibility?.Member is { } member ? $"{member.Id} · {member.RoleName}" : string.Empty;

    /// <summary>Độc giả còn nợ phạt đã ghi nhận: thủ thư thu tiền mặt tại quầy (BR-16) để mở lại quyền mượn.</summary>
    public bool HasDebt => (_eligibility?.UnpaidFines ?? 0) > 0;

    public ICommand CollectDebtCommand { get; }

    public string DebtText => ReaderText.Money(_eligibility?.UnpaidFines ?? 0);

    private int MaxAllowedLoans => _eligibility?.MaxLoans ?? LoanPolicy.MaxActiveLoans;

    public string ActiveLoansText => _eligibility is { IsActiveLoansKnown: false }
        ? "—"
        : $"{(_eligibility?.ActiveLoans ?? 0) + Cart.Count} / {MaxAllowedLoans}";

    public string CartTitle => $"Sách đã quét ({Cart.Count})";

    public bool HasCart => Cart.Count > 0;

    public int CartCount => Cart.Count;

    public string DueDateText => ReaderText.Date(_clock.Now.Date.AddDays(LoanPolicy.LoanDays));

    public string LoanPeriodText => $"{LoanPolicy.LoanDays} ngày";

    public bool CanConfirm => !_isBusy && IsEligible && Cart.Count > 0;

    private async Task VerifyMemberAsync(object? parameter)
    {
        if (string.IsNullOrWhiteSpace(_memberCode))
        {
            _toasts.Show("Nhập hoặc quét mã thẻ độc giả.", ToastKind.Warning, "Thiếu thông tin");
            return;
        }

        SetBusy(true);
        try
        {
            Cart.Clear();
            await LoadEligibilityAsync(_memberCode);
            if (_eligibility is { IsEligible: true })
            {
                _toasts.Show("Độc giả hợp lệ, đủ điều kiện mượn.", ToastKind.Success, "Xác minh thẻ");
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task CollectDebtAsync(object? parameter)
    {
        var member = _eligibility?.Member;
        if (member == null || !HasDebt)
        {
            return;
        }

        var amount = ReaderText.Money(_eligibility!.UnpaidFines);
        if (_dialogs != null
            && !await _dialogs.ConfirmAsync("Thu nợ phạt", $"Xác nhận đã thu {amount} tiền mặt từ {member.FullName}?", "Đã thu tiền"))
        {
            return;
        }

        SetBusy(true);
        try
        {
            var result = await _loans.CollectFinesAsync(member.Id);
            _toasts.Show(
                result.Message ?? (result.Success ? "Đã thu nợ phạt." : "Không thu được nợ phạt."),
                result.Success ? ToastKind.Success : ToastKind.Danger,
                "Thu nợ phạt");
            if (result.Success)
            {
                // Kiểm tra lại điều kiện: hết nợ thì độc giả được mượn trở lại (BR-07)
                await LoadEligibilityAsync(member.Id);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task AddBookAsync(object? parameter)
    {
        if (!IsEligible || _eligibility?.Member == null)
        {
            _toasts.Show("Hãy kiểm tra thẻ và chỉ tiếp tục khi độc giả đủ điều kiện.", ToastKind.Warning, "Thiếu thông tin");
            return;
        }

        if (string.IsNullOrWhiteSpace(_bookCode))
        {
            _toasts.Show("Nhập hoặc quét mã vạch của bản sao.", ToastKind.Warning, "Thiếu thông tin");
            return;
        }

        SetBusy(true);
        try
        {
            var scan = await _loans.ScanCopyForBorrowAsync(_eligibility.Member.Id, _bookCode);
            if (!scan.Success || scan.Value == null)
            {
                _toasts.Show(scan.Message ?? "Không thể thêm bản sao này.", ToastKind.Danger, "Không thể mượn");
                return;
            }

            var copy = scan.Value;
            if (Cart.Any(c => c.Barcode == copy.Barcode))
            {
                _toasts.Show($"Bản {copy.Barcode} đã có trong phiếu mượn.", ToastKind.Warning, "Bản sao trùng");
                return;
            }

            if (Cart.Any(c => c.Book.Id == copy.Book.Id))
            {
                _toasts.Show($"Phiếu đã có một bản của “{copy.Title}”. Mỗi đầu sách chỉ mượn một bản.", ToastKind.Warning, "Sách trùng");
                return;
            }

            var maxLoans = MaxAllowedLoans;
            var room = maxLoans - _eligibility.ActiveLoans - Cart.Count;
            if (room < 1)
            {
                _toasts.Show(
                    $"Độc giả đã mượn {_eligibility.ActiveLoans}/{maxLoans}, chỉ được thêm tối đa {Math.Max(0, maxLoans - _eligibility.ActiveLoans)} cuốn.",
                    ToastKind.Danger,
                    "Vượt hạn mức");
                return;
            }

            Cart.Add(copy);
            BookCode = string.Empty;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task ConfirmAsync(object? parameter)
    {
        if (_eligibility?.Member == null)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var result = await _loans.CreateLoansAsync(_eligibility.Member.Id, Cart.Select(c => c.Barcode).ToList());
            if (result.Success)
            {
                _toasts.Show(result.Message ?? "Mượn sách thành công.", ToastKind.Success, "Mượn sách");
                Reset();
            }
            else
            {
                _toasts.Show(result.Message ?? "Không thể lập phiếu mượn.", ToastKind.Danger, "Không thể mượn");
                // Dữ liệu có thể đã đổi: kiểm tra lại độc giả để hiển thị đúng
                await LoadEligibilityAsync(_memberCode);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>
    /// Kiểm tra thẻ độc giả. Lỗi tải (mất mạng, 500…) KHÔNG được coi là "không đủ điều kiện": báo lỗi và bỏ kết quả cũ
    /// để thủ thư không lập phiếu theo dữ liệu có thể đã lỗi thời.
    /// </summary>
    private async Task LoadEligibilityAsync(string memberCode)
    {
        var result = await _loans.GetBorrowEligibilityAsync(memberCode);
        if (result.Success)
        {
            Eligibility = result.Value;
            return;
        }

        Eligibility = null;
        _toasts.Show(result.Message ?? "Không kiểm tra được thẻ độc giả. Vui lòng thử lại.", ToastKind.Danger, "Kiểm tra thẻ");
    }

    private void ClearCart()
    {
        Cart.Clear();
    }

    private void Reset()
    {
        Cart.Clear();
        _memberCode = string.Empty;
        _bookCode = string.Empty;
        OnPropertyChanged(nameof(MemberCode));
        OnPropertyChanged(nameof(BookCode));
        Eligibility = null;
    }

    private void SetBusy(bool value)
    {
        _isBusy = value;
        CommandManager.InvalidateRequerySuggested();
        OnPropertyChanged(nameof(CanConfirm));
    }

    private void RaiseCartChanged()
    {
        RefreshVisibleCart();
        OnPropertyChanged(nameof(CartTitle));
        OnPropertyChanged(nameof(HasCart));
        OnPropertyChanged(nameof(CartCount));
        OnPropertyChanged(nameof(ActiveLoansText));
        OnPropertyChanged(nameof(CanConfirm));
        CommandManager.InvalidateRequerySuggested();
    }

    private void RefreshVisibleCart()
    {
        VisibleCart.Clear();
        foreach (var copy in Cart.Where(c => TextSearch.MatchesAny(_filterText, c.Title, c.Barcode, c.CallNumber, c.Book.Author, c.Book.Isbn)))
        {
            VisibleCart.Add(copy);
        }
    }
}
