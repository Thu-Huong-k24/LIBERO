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
    private string _keyword = string.Empty;
    private int _selectedTab;

    public MyLoansViewModel(ILoanService loans, ISessionContext session, IToastService toasts, INavigationService navigation, IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _loans = loans;
        _session = session;
        _toasts = toasts;
        _navigation = navigation;

        RenewCommand = new AsyncRelayCommand(RenewAsync);
        OpenBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is LoanRowViewModel row)
            {
                _navigation.Navigate(AppRoute.BookDetail, row.BookId);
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

    public ObservableCollection<LoanRowViewModel> FineRows { get; } = new();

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
        $"Mượn tối đa {LoanPolicy.MaxActiveLoans} cuốn · {LoanPolicy.LoanDays} ngày · gia hạn {LoanPolicy.MaxRenewals} lần (+{LoanPolicy.RenewDays} ngày)";

    public string ActiveTabText => $"Đang mượn ({_all.Count(l => l.DisplayStatus != LoanDisplayStatus.Returned)})";

    public string HistoryTabText => $"Lịch sử ({_all.Count(l => l.DisplayStatus == LoanDisplayStatus.Returned)})";

    public string FineTabText => $"Tiền phạt ({_all.Count(l => l.Loan.Fine > 0)})";

    public int OverdueCount => _all.Count(l => l.IsOverdue);

    public int DueSoonCount => _all.Count(l => l.IsDueSoon);

    public bool HasNotice => OverdueCount > 0;

    public string NoticeText => OverdueCount > 0
        ? $"Bạn đang có {OverdueCount} sách quá hạn. Hãy trả sách tại quầy thủ thư; khi còn sách quá hạn bạn chưa thể gia hạn sách khác (BR-03)."
        : string.Empty;

    /// <summary>Tổng tiền phạt chưa thanh toán (gồm khoản tạm tính của sách chưa trả).</summary>
    public string UnpaidFineText => ReaderText.Money(_all.Where(l => !l.Loan.IsFinePaid).Sum(l => l.Loan.Fine));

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
        await Task.WhenAll(loansTask, checksTask);
        cancellationToken.ThrowIfCancellationRequested();

        var checks = checksTask.Result.ValueOrThrow();
        _all = loansTask.Result.ValueOrThrow().Items
            .Select(l => new LoanRowViewModel(l, _clock.Now, checks.TryGetValue(l.Id, out var check) ? check : null))
            .ToList();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var visible = _all.Where(l => TextSearch.MatchesAny(_keyword, l.Id, l.Title, l.Author)).ToList();

        Replace(ActiveRows, visible.Where(l => l.DisplayStatus != LoanDisplayStatus.Returned).OrderBy(l => l.Loan.DueDate));
        Replace(HistoryRows, visible.Where(l => l.DisplayStatus == LoanDisplayStatus.Returned).OrderByDescending(l => l.Loan.ReturnDate));
        Replace(FineRows, visible.Where(l => l.Loan.Fine > 0).OrderByDescending(l => l.Loan.BorrowDate));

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

    private static void Replace(ObservableCollection<LoanRowViewModel> target, IEnumerable<LoanRowViewModel> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}
