using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Tab "Mượn sách" của quầy (UC-10): kiểm tra thẻ độc giả theo BR-07, quét từng cuốn (kiểm tra tồn kho và hạn mức),
/// xác nhận để lập phiếu mượn 14 ngày. Việc kiểm tra điều kiện và ghi dữ liệu do ILoanService thực hiện.
/// "Mã vạch" hiện là ISBN hoặc mã sách (chưa có BookCopy nên chưa quét theo bản sao).
/// </summary>
public sealed class BorrowDeskViewModel : ViewModelBase
{
    private readonly ILoanService _loans;
    private readonly IBookService _books;
    private readonly IToastService _toasts;

    private string _memberCode = string.Empty;
    private string _bookCode = string.Empty;
    private BorrowEligibility? _eligibility;
    private bool _isBusy;

    public BorrowDeskViewModel(ILoanService loans, IBookService books, IToastService toasts)
    {
        _loans = loans;
        _books = books;
        _toasts = toasts;

        VerifyMemberCommand = new AsyncRelayCommand(VerifyMemberAsync, _ => !_isBusy);
        AddBookCommand = new AsyncRelayCommand(AddBookAsync, _ => !_isBusy);
        RemoveBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is Book book && Cart.Remove(book))
            {
                RaiseCartChanged();
            }
        });
        ClearCartCommand = new RelayCommand(_ => ClearCart());
        ConfirmCommand = new AsyncRelayCommand(ConfirmAsync, _ => CanConfirm);
        CancelCommand = new RelayCommand(_ => Reset());
        Cart.CollectionChanged += (_, _) => RaiseCartChanged();
    }

    public ObservableCollection<Book> Cart { get; } = new();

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

    public string DebtText => ReaderText.Money(_eligibility?.UnpaidFines ?? 0);

    public string ActiveLoansText => $"{(_eligibility?.ActiveLoans ?? 0) + Cart.Count} / {LoanPolicy.MaxActiveLoans}";

    public string CartTitle => $"Sách đã quét ({Cart.Count})";

    public bool HasCart => Cart.Count > 0;

    public int CartCount => Cart.Count;

    public string DueDateText => ReaderText.Date(MockDataSeed.Now.Date.AddDays(LoanPolicy.LoanDays));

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
            Eligibility = await _loans.GetBorrowEligibilityAsync(_memberCode);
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

    private async Task AddBookAsync(object? parameter)
    {
        if (!IsEligible || _eligibility?.Member == null)
        {
            _toasts.Show("Hãy kiểm tra thẻ và chỉ tiếp tục khi độc giả đủ điều kiện.", ToastKind.Warning, "Thiếu thông tin");
            return;
        }

        if (string.IsNullOrWhiteSpace(_bookCode))
        {
            _toasts.Show("Nhập hoặc quét mã vạch / ISBN của sách.", ToastKind.Warning, "Thiếu thông tin");
            return;
        }

        SetBusy(true);
        try
        {
            var book = await _books.GetBookByCodeAsync(_bookCode);
            if (book == null)
            {
                _toasts.Show("Không tìm thấy sách với mã vừa nhập.", ToastKind.Danger, "Không thể mượn");
                return;
            }

            if (Cart.Any(b => b.Id == book.Id))
            {
                _toasts.Show($"“{book.Title}” đã có trong phiếu mượn.", ToastKind.Warning, "Sách trùng");
                return;
            }

            if (book.AvailableCopies < 1)
            {
                _toasts.Show("Sách đã hết hoặc đang được người khác đặt giữ.", ToastKind.Danger, "Không thể mượn");
                return;
            }

            var room = LoanPolicy.MaxActiveLoans - _eligibility.ActiveLoans - Cart.Count;
            if (room < 1)
            {
                _toasts.Show(
                    $"Độc giả đã mượn {_eligibility.ActiveLoans}/{LoanPolicy.MaxActiveLoans}, chỉ được thêm tối đa {LoanPolicy.MaxActiveLoans - _eligibility.ActiveLoans} cuốn.",
                    ToastKind.Danger,
                    "Vượt hạn mức");
                return;
            }

            Cart.Add(book);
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
            var result = await _loans.CreateLoansAsync(_eligibility.Member.Id, Cart.Select(b => b.Id).ToList());
            if (result.Success)
            {
                _toasts.Show(result.Message ?? "Mượn sách thành công.", ToastKind.Success, "Mượn sách");
                Reset();
            }
            else
            {
                _toasts.Show(result.Message ?? "Không thể lập phiếu mượn.", ToastKind.Danger, "Không thể mượn");
                // Dữ liệu có thể đã đổi: kiểm tra lại độc giả để hiển thị đúng
                Eligibility = await _loans.GetBorrowEligibilityAsync(_memberCode);
            }
        }
        finally
        {
            SetBusy(false);
        }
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
        OnPropertyChanged(nameof(CartTitle));
        OnPropertyChanged(nameof(HasCart));
        OnPropertyChanged(nameof(CartCount));
        OnPropertyChanged(nameof(ActiveLoansText));
        OnPropertyChanged(nameof(CanConfirm));
        CommandManager.InvalidateRequerySuggested();
    }
}
