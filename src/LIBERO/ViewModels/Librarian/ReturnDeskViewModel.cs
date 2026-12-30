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
/// Tab "Trả sách" của quầy (UC-11): quét mã sách, chọn phiếu mượn đang mở, chọn tình trạng (Tốt / Hỏng / Mất), xem phí
/// (phạt quá hạn BR-05, đền bù BR-06) rồi xác nhận. Công thức phí dùng chung LoanPolicy; ghi dữ liệu do ILoanService.
/// Quét mã vạch bản sao nên xác định đúng một phiếu; ISBN không dùng để trả.
/// </summary>
public sealed class ReturnDeskViewModel : ViewModelBase
{
    private readonly IClock _clock;
    private static readonly string[] ConditionNames = { "Tốt (Good)", "Hỏng (Damaged)", "Mất (Lost)" };

    private readonly ILoanService _loans;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;

    private string _scanCode = string.Empty;
    private string _scanMessage = string.Empty;
    private string _filterText = string.Empty;
    private LoanRowViewModel? _selectedLoan;
    private int _conditionIndex;
    private bool _feeCollected;
    private bool _isBusy;

    public ReturnDeskViewModel(ILoanService loans, IDialogService dialogs, IToastService toasts, IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _loans = loans;
        _dialogs = dialogs;
        _toasts = toasts;

        ScanCommand = new AsyncRelayCommand(ScanAsync, _ => !_isBusy);
        ConfirmReturnCommand = new AsyncRelayCommand(ConfirmReturnAsync, _ => CanConfirm);
        ClearCommand = new RelayCommand(_ => Clear());
    }

    public ObservableCollection<LoanRowViewModel> Candidates { get; } = new();

    public ObservableCollection<LoanRowViewModel> VisibleCandidates { get; } = new();

    public string FilterText => _filterText;

    public void ApplyFilter(string? text)
    {
        text ??= string.Empty;
        if (_filterText == text) return;
        _filterText = text;
        RefreshVisibleCandidates();
    }

    public IReadOnlyList<string> Conditions => ConditionNames;

    public ICommand ScanCommand { get; }
    public ICommand ConfirmReturnCommand { get; }
    public ICommand ClearCommand { get; }

    public string ScanCode
    {
        get => _scanCode;
        set => SetProperty(ref _scanCode, value);
    }

    public string ScanMessage
    {
        get => _scanMessage;
        private set
        {
            if (SetProperty(ref _scanMessage, value))
            {
                OnPropertyChanged(nameof(HasScanMessage));
            }
        }
    }

    public bool HasScanMessage => _scanMessage.Length > 0;

    public bool HasCandidates => Candidates.Count > 0;

    public bool HasMultipleCandidates => Candidates.Count > 1;

    public LoanRowViewModel? SelectedLoan
    {
        get => _selectedLoan;
        set
        {
            if (SetProperty(ref _selectedLoan, value))
            {
                FeeCollected = false;
                RaiseFeeChanged();
            }
        }
    }

    public int ConditionIndex
    {
        get => _conditionIndex;
        set
        {
            if (SetProperty(ref _conditionIndex, Math.Clamp(value, 0, 2)))
            {
                RaiseFeeChanged();
            }
        }
    }

    public bool FeeCollected
    {
        get => _feeCollected;
        set => SetProperty(ref _feeCollected, value);
    }

    public ReturnCondition Condition => (ReturnCondition)_conditionIndex;

    public bool HasSelection => _selectedLoan != null;

    // Phiếu từ API: dùng số ngày trễ và phạt tạm tính của máy chủ (ngày lịch VN, FineRate hiện hành). Mock: tự tính theo đồng hồ.
    private int DaysLate => _selectedLoan?.Loan is not { } loan ? 0
        : loan.OverdueDaysFromServer ?? LoanPolicy.DaysLate(loan.DueDate, _clock.Now);

    private decimal LateFine => _selectedLoan?.Loan is not { } loan ? 0
        : loan.OverdueDaysFromServer is not null ? loan.Fine : LoanPolicy.LateFine(loan.DueDate, _clock.Now);

    private decimal FinePerDayShown => DaysLate > 0 && _selectedLoan?.Loan.OverdueDaysFromServer is not null
        ? LateFine / DaysLate
        : LoanPolicy.FinePerDay;

    private decimal Compensation => _selectedLoan?.Loan.Book is { } book && Condition != ReturnCondition.Good
        ? LoanPolicy.Compensation(book.Price)
        : 0;

    private decimal Total => LateFine + Compensation;

    public string LateLabel => $"Phạt quá hạn ({DaysLate} ngày × {FinePerDayShown:N0} ₫)";

    public string LateFineText => ReaderText.Money(LateFine);

    public string CompensationLabel => $"Đền bù hỏng/mất (100% giá + {LoanPolicy.ProcessingFee:N0} ₫)";

    public string CompensationText => ReaderText.Money(Compensation);

    public string TotalText => ReaderText.Money(Total);

    public bool HasFee => Total > 0;

    public string DueNote => _selectedLoan == null
        ? string.Empty
        : DaysLate > 0 ? $"{_selectedLoan.DueDateText} · trễ {DaysLate} ngày" : $"{_selectedLoan.DueDateText} · đúng hạn";

    public bool CanConfirm => !_isBusy && _selectedLoan != null;

    private async Task ScanAsync(object? parameter)
    {
        if (string.IsNullOrWhiteSpace(_scanCode))
        {
            ScanMessage = "Nhập hoặc quét mã vạch của bản sao cần trả.";
            return;
        }

        SetBusy(true);
        try
        {
            var found = await _loans.FindActiveLoanAsync(_scanCode);
            Candidates.Clear();
            SelectedLoan = null;

            if (!found.Success || found.Value == null)
            {
                ScanMessage = found.Message ?? "Không tìm thấy phiếu đang mượn nào khớp với mã này.";
            }
            else
            {
                // Mã vạch xác định đúng một bản sao nên có tối đa một phiếu đang mở
                ScanMessage = string.Empty;
                Candidates.Add(new LoanRowViewModel(found.Value, _clock.Now, null));
                SelectedLoan = Candidates[0];
            }

            RefreshVisibleCandidates();
            OnPropertyChanged(nameof(HasCandidates));
            OnPropertyChanged(nameof(HasMultipleCandidates));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task ConfirmReturnAsync(object? parameter)
    {
        if (_selectedLoan == null)
        {
            return;
        }

        if (Condition != ReturnCondition.Good)
        {
            var confirmed = await _dialogs.ConfirmAsync(
                "Xác nhận tình trạng sách",
                $"Ghi nhận “{_selectedLoan.Title}” {(Condition == ReturnCondition.Lost ? "bị MẤT" : "bị HỎNG")}. Độc giả phải đền bù {ReaderText.Money(Compensation)}"
                + $" (tổng thu {ReaderText.Money(Total)}). Tiếp tục?",
                "Xác nhận",
                "Quay lại",
                isDanger: true);
            if (!confirmed)
            {
                return;
            }
        }

        SetBusy(true);
        try
        {
            var result = await _loans.ReturnBookAsync(_selectedLoan.Id, Condition, _feeCollected);
            _toasts.Show(
                result.Message ?? (result.Success ? "Trả sách thành công." : "Không thể trả sách."),
                result.Success ? ToastKind.Success : ToastKind.Danger,
                "Trả sách");

            if (result.Success)
            {
                Clear();
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void Clear()
    {
        _scanCode = string.Empty;
        OnPropertyChanged(nameof(ScanCode));
        ScanMessage = string.Empty;
        Candidates.Clear();
        RefreshVisibleCandidates();
        SelectedLoan = null;
        ConditionIndex = 0;
        OnPropertyChanged(nameof(HasCandidates));
        OnPropertyChanged(nameof(HasMultipleCandidates));
    }

    private void RefreshVisibleCandidates()
    {
        VisibleCandidates.Clear();
        foreach (var row in Candidates.Where(r => TextSearch.MatchesAny(_filterText, r.Id, r.Title, r.CopyBarcode, r.BorrowerName, r.Author)))
        {
            VisibleCandidates.Add(row);
        }
    }

    private void SetBusy(bool value)
    {
        _isBusy = value;
        CommandManager.InvalidateRequerySuggested();
        OnPropertyChanged(nameof(CanConfirm));
    }

    private void RaiseFeeChanged()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(LateLabel));
        OnPropertyChanged(nameof(LateFineText));
        OnPropertyChanged(nameof(CompensationLabel));
        OnPropertyChanged(nameof(CompensationText));
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(HasFee));
        OnPropertyChanged(nameof(DueNote));
        OnPropertyChanged(nameof(CanConfirm));
        CommandManager.InvalidateRequerySuggested();
    }
}
