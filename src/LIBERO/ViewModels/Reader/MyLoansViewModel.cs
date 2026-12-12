using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Sách của tôi (Đang mượn): 3 tab Đang mượn / Lịch sử / Tiền phạt. Phân biệt Đang mượn, Sắp đến hạn (còn 2 ngày trở xuống)
/// và Quá hạn theo hạn trả. Gia hạn theo BR-03 do ILoanService thực hiện; khả năng gia hạn và lý do không gia hạn được
/// lấy từ dịch vụ. Không có trả sách hay thu tiền phạt ở màn này (việc của thủ thư).
/// </summary>
public sealed class MyLoansViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private readonly ILoanService _loans;
    private readonly ISessionContext _session;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;

    private List<LoanRowViewModel> _all = new();
    private List<FineRowViewModel> _allFines = new();
    private int _maxLoans = LoanPolicy.MaxActiveLoans;
    private string _keyword = string.Empty;
    private int _selectedTab;

    public MyLoansViewModel(
        ILoanService loans,
        ISessionContext session,
        IToastService toasts,
        INavigationService navigation,
        IClock? clock = null,
        int initialTab = 0)
    {
        _clock = clock ?? MockClock.Instance;
        _loans = loans;
        _session = session;
        _toasts = toasts;
        _navigation = navigation;
        _selectedTab = Math.Clamp(initialTab, 0, 2);

        RenewCommand = new AsyncRelayCommand(RenewAsync);
        OpenBookCommand = new RelayCommand(parameter =>
        {
            var bookId = parameter switch
            {
                LoanRowViewModel row => row.BookId,
                FineRowViewModel fineRow => fineRow.BookId,
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(bookId))
            {
                _navigation.Navigate(AppRoute.BookDetail, bookId);
            }
        });
        BrowseCommand = new RelayCommand(_ => _navigation.NavigateRoot(AppRoute.Browse));

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc phiếu mượn: mã, tên sách...";

    public override bool CanSearch => true;

    public override string InitialSearchText => _keyword;

    public override void ApplySearch(string text)
    {
        _keyword = text ?? string.Empty;
        ApplyFilter();
    }

    public ObservableCollection<LoanRowViewModel> ActiveRows { get; } = new();

    public ObservableCollection<LoanRowViewModel> HistoryRows { get; } = new();

    public ObservableCollection<FineRowViewModel> FineRows { get; } = new();

    public ICommand RenewCommand { get; }

    public ICommand OpenBookCommand { get; }

    public ICommand BrowseCommand { get; }

    /// <summary>0 = Đang mượn, 1 = Lịch sử, 2 = Tiền phạt.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (SetProperty(ref _selectedTab, value))
            {
                OnPropertyChanged(nameof(IsActiveTab));
                OnPropertyChanged(nameof(IsHistoryTab));
                OnPropertyChanged(nameof(IsFineTab));
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(EmptyTitle));
            }
        }
    }

    public bool IsActiveTab => SelectedTab == 0;
    public bool IsHistoryTab => SelectedTab == 1;
    public bool IsFineTab => SelectedTab == 2;

    public string RulesText =>
        $"Mượn tối đa {_maxLoans} cuốn · {LoanPolicy.LoanDays} ngày · gia hạn {LoanPolicy.MaxRenewals} lần (+{LoanPolicy.RenewDays} ngày)";

    public string ActiveTabText => $"Đang mượn ({_all.Count(l => l.DisplayStatus != LoanDisplayStatus.Returned)})";

    public string HistoryTabText => $"Lịch sử ({_all.Count(l => l.DisplayStatus == LoanDisplayStatus.Returned)})";

    public string FineTabText => $"Tiền phạt ({_allFines.Count})";

    public int OverdueCount => _all.Count(l => l.IsOverdue);

    public int DueSoonCount => _all.Count(l => l.IsDueSoon);

    public bool HasNotice => OverdueCount > 0;

    public string NoticeText => OverdueCount > 0
        ? $"Bạn đang có {OverdueCount} sách quá hạn. Hãy trả sách tại quầy thủ thư; khi còn sách quá hạn bạn chưa thể gia hạn sách khác (BR-03)."
        : string.Empty;

    /// <summary>Tổng tiền phạt chưa thanh toán (gồm khoản tạm tính của sách chưa trả).</summary>
    public string UnpaidFineText => ReaderText.Money(_allFines.Where(f => !f.IsPaid).Sum(f => f.Amount));

    public bool IsEmpty => !IsLoading && !HasError && SelectedTab switch
    {
        0 => ActiveRows.Count == 0,
        1 => HistoryRows.Count == 0,
        _ => FineRows.Count == 0
    };

    public string EmptyTitle => SelectedTab switch
    {
        0 => "Bạn chưa mượn cuốn sách nào",
        1 => "Chưa có lịch sử mượn",
        _ => "Bạn không có khoản phạt nào"
    };

    public string EmptyDescription => string.IsNullOrWhiteSpace(_keyword)
        ? "Tìm một cuốn sách và đến quầy thủ thư để mượn."
        : "Không có phiếu nào khớp nội dung lọc.";

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var userId = _session.UserId;
        var loansTask = _loans.GetLoansAsync(new LoanQuery(BorrowerId: userId, PageSize: 200), cancellationToken);
        var checksTask = _loans.GetRenewalChecksAsync(userId, cancellationToken);
        var finesTask = _loans.GetMyFinesAsync(userId, cancellationToken);
        var maxLoansTask = _loans.GetMaxActiveLoansAsync(cancellationToken);
        await Task.WhenAll(loansTask, checksTask, finesTask, maxLoansTask);
        cancellationToken.ThrowIfCancellationRequested();

        _maxLoans = maxLoansTask.Result.ValueOrThrow();
        var checks = checksTask.Result.ValueOrThrow();
        _all = loansTask.Result.ValueOrThrow().Items
            .Select(l => new LoanRowViewModel(l, _clock.Now, checks.TryGetValue(l.Id, out var check) ? check : null))
            .ToList();

        var loansByKey = new Dictionary<string, LoanRowViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _all)
        {
            loansByKey.TryAdd(row.Id, row);
            if (!string.IsNullOrWhiteSpace(row.Loan.LoanCode))
                loansByKey.TryAdd(row.Loan.LoanCode, row);
        }

        var fineRows = new List<FineRowViewModel>();
        foreach (var fine in finesTask.Result.ValueOrThrow())
        {
            var matched = loansByKey.GetValueOrDefault(fine.LoanCode) ?? loansByKey.GetValueOrDefault(fine.LoanId);
            var enriched = new FineItem
            {
                Id = fine.Id,
                LoanId = fine.LoanId,
                LoanCode = string.IsNullOrWhiteSpace(fine.LoanCode) ? (matched?.Loan.LoanCode ?? matched?.Id ?? fine.LoanId) : fine.LoanCode,
                BookId = !string.IsNullOrWhiteSpace(fine.BookId) ? fine.BookId : matched?.BookId ?? string.Empty,
                BookTitle = !string.IsNullOrWhiteSpace(fine.BookTitle) ? fine.BookTitle : matched?.Title ?? "Phiếu mượn",
                Reason = fine.Reason,
                Amount = fine.Amount,
                IsPaid = fine.IsPaid,
                IsProvisional = fine.IsProvisional,
                CreatedAt = fine.CreatedAt,
                PaidAt = fine.PaidAt,
                Book = fine.Book ?? matched?.Loan.Book
            };
            fineRows.Add(new FineRowViewModel(enriched));
        }

        // Phiếu chưa trả đang quá hạn có khoản phạt tạm tính (chưa có bản ghi trong bảng fines)
        foreach (var row in _all.Where(l => l.Loan.ReturnDate == null && l.Loan.Fine > 0))
        {
            var displayLoanCode = string.IsNullOrWhiteSpace(row.Loan.LoanCode) ? row.Id : row.Loan.LoanCode;
            fineRows.Add(new FineRowViewModel(new FineItem
            {
                Id = $"{row.Id}-provisional",
                LoanId = row.Id,
                LoanCode = displayLoanCode,
                BookId = row.BookId,
                BookTitle = row.Title,
                Reason = row.FineReason,
                Amount = row.Loan.Fine,
                IsPaid = false,
                IsProvisional = true,
                CreatedAt = row.Loan.BorrowDate,
                Book = row.Loan.Book
            }));
        }

        _allFines = fineRows;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var visible = _all.Where(l => TextSearch.MatchesAny(_keyword, l.Id, l.Loan.LoanCode, l.Title, l.Author)).ToList();
        var visibleFines = _allFines
            .Where(f => TextSearch.MatchesAny(_keyword, f.Id, f.Title, f.Author, f.FineReason))
            .OrderBy(f => f.IsPaid)
            .ThenByDescending(f => f.Item.CreatedAt);

        Replace(ActiveRows, visible.Where(l => l.DisplayStatus != LoanDisplayStatus.Returned).OrderBy(l => l.Loan.DueDate));
        Replace(HistoryRows, visible.Where(l => l.DisplayStatus == LoanDisplayStatus.Returned).OrderByDescending(l => l.Loan.ReturnDate));
        Replace(FineRows, visibleFines);

        OnPropertyChanged(nameof(RulesText));
        OnPropertyChanged(nameof(ActiveTabText));
        OnPropertyChanged(nameof(HistoryTabText));
        OnPropertyChanged(nameof(FineTabText));
        OnPropertyChanged(nameof(OverdueCount));
        OnPropertyChanged(nameof(DueSoonCount));
        OnPropertyChanged(nameof(HasNotice));
        OnPropertyChanged(nameof(NoticeText));
        OnPropertyChanged(nameof(UnpaidFineText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
    }

    private async Task RenewAsync(object? parameter)
    {
        if (parameter is not LoanRowViewModel row)
        {
            return;
        }

        var result = await _loans.RenewAsync(row.Id);
        _toasts.Show(
            result.Message ?? (result.Success ? "Gia hạn thành công." : "Không thể gia hạn."),
            result.Success ? ToastKind.Success : ToastKind.Warning,
            "Gia hạn sách");

        await LoadAsync();
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}
