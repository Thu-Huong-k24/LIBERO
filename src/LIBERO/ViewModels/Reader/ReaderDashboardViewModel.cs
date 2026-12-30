using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Controls;
using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Trang chủ Độc giả: hero tìm sách, 4 thẻ KPI (đang mượn, sắp đến hạn, quá hạn, đặt giữ còn hiệu lực), thao tác nhanh,
/// bảng sách cần trả, sách nổi bật và banner khẩu hiệu. Số liệu tính từ cùng dữ liệu mà các màn hình khác dùng,
/// nên luôn khớp với danh sách. Không có xu hướng theo thời gian (chưa có dữ liệu) nên không hiện icon tăng/giảm.
/// </summary>
public sealed class ReaderDashboardViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private readonly IBookService _books;
    private readonly ILoanService _loans;
    private readonly IReservationService _reservations;
    private readonly ISessionContext _session;
    private readonly INavigationService _navigation;

    private string _heroKeyword = string.Empty;
    private string _searchKeyword = string.Empty;
    private List<LoanRowViewModel> _allDueLoans = new();
    private List<Book> _allFeaturedBooks = new();
    private int _activeLoans;
    private int _maxLoans = LoanPolicy.MaxActiveLoans;
    private int _dueSoon;
    private int _overdue;
    private int _activeReservations;

    public ReaderDashboardViewModel(
        IBookService books,
        ILoanService loans,
        IReservationService reservations,
        ISessionContext session,
        INavigationService navigation,
        IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _books = books;
        _loans = loans;
        _reservations = reservations;
        _session = session;
        _navigation = navigation;

        SearchCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.Browse, _heroKeyword.Trim()));
        KeywordChipCommand = new RelayCommand(parameter =>
        {
            if (parameter is string keyword)
            {
                _navigation.Navigate(AppRoute.Browse, keyword);
            }
        });
        OpenBookCommand = new RelayCommand(parameter =>
        {
            switch (parameter)
            {
                case Book book:
                    _navigation.Navigate(AppRoute.BookDetail, book.Id);
                    break;
                case LoanRowViewModel row:
                    _navigation.Navigate(AppRoute.BookDetail, row.BookId);
                    break;
            }
        });
        GoCommand = new RelayCommand(parameter =>
        {
            if (parameter is AppRoute route)
            {
                _navigation.Navigate(route);
            }
        });

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc sách cần trả hoặc sách nổi bật...";
    public override bool CanSearch => true;
    public override string InitialSearchText => _searchKeyword;
    public override void ApplySearch(string text)
    {
        text ??= string.Empty;
        if (_searchKeyword == text) return;
        _searchKeyword = text;
        ApplyFilter();
    }

    public IReadOnlyList<string> PopularKeywords { get; } = new[] { "Algorithms", "Machine learning", "Kinh tế vi mô" };

    public ObservableCollection<LoanRowViewModel> DueLoans { get; } = new();

    public ObservableCollection<Book> FeaturedBooks { get; } = new();

    public ICommand SearchCommand { get; }

    public ICommand KeywordChipCommand { get; }

    public ICommand OpenBookCommand { get; }

    /// <summary>Tham số: AppRoute (Browse, MyLoans, Reservations, Wishlist).</summary>
    public ICommand GoCommand { get; }

    public string Greeting => $"Xin chào, {_session.DisplayName}";

    public string HeroKeyword
    {
        get => _heroKeyword;
        set => SetProperty(ref _heroKeyword, value);
    }

    public string ActiveLoansText => $"{_activeLoans} / {_maxLoans}";

    public string DueSoonText => _dueSoon.ToString();

    public string OverdueText => _overdue.ToString();

    public string ActiveReservationsText => _activeReservations.ToString();

    public BadgeKind DueSoonTone => _dueSoon > 0 ? BadgeKind.Warning : BadgeKind.Success;

    public BadgeKind OverdueTone => _overdue > 0 ? BadgeKind.Danger : BadgeKind.Success;

    public bool HasDueLoans => DueLoans.Count > 0;

    public bool HasFeaturedBooks => FeaturedBooks.Count > 0;

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var userId = _session.UserId;
        var loansTask = _loans.GetLoansAsync(new LoanQuery(BorrowerId: userId, PageSize: 200), cancellationToken);
        var reservationsTask = _reservations.GetReservationsAsync(userId, new ReservationQuery(), cancellationToken);
        var featuredTask = _books.GetFeaturedBooksAsync(5, cancellationToken);
        var maxLoansTask = _loans.GetMaxActiveLoansAsync(cancellationToken);
        await Task.WhenAll(loansTask, reservationsTask, featuredTask, maxLoansTask);
        cancellationToken.ThrowIfCancellationRequested();

        _maxLoans = maxLoansTask.Result.ValueOrThrow();

        var now = _clock.Now;
        var rows = loansTask.Result.ValueOrThrow().Items
            .Where(l => l.Status != LoanStatus.Returned)
            .Select(l => new LoanRowViewModel(l, now, null))
            .OrderBy(r => r.Loan.DueDate)
            .ToList();

        _activeLoans = rows.Count;
        _dueSoon = rows.Count(r => r.IsDueSoon);
        _overdue = rows.Count(r => r.IsOverdue);
        _activeReservations = reservationsTask.Result.ValueOrThrow().Count(r => r.IsActive);

        _allDueLoans = rows;
        _allFeaturedBooks = featuredTask.Result.ValueOrThrow().ToList();
        ApplyFilter();

        OnPropertyChanged(nameof(ActiveLoansText));
        OnPropertyChanged(nameof(DueSoonText));
        OnPropertyChanged(nameof(OverdueText));
        OnPropertyChanged(nameof(ActiveReservationsText));
        OnPropertyChanged(nameof(DueSoonTone));
        OnPropertyChanged(nameof(OverdueTone));
    }

    private void ApplyFilter()
    {
        var dueSource = string.IsNullOrWhiteSpace(_searchKeyword)
            ? _allDueLoans.Take(5)
            : _allDueLoans.Where(r => TextSearch.MatchesAny(_searchKeyword, r.Id, r.Title, r.Author, r.CopyBarcode, r.Loan.Book?.Isbn));
        DueLoans.Clear();
        foreach (var row in dueSource)
        {
            DueLoans.Add(row);
        }

        FeaturedBooks.Clear();
        foreach (var book in _allFeaturedBooks.Where(b => TextSearch.MatchesAny(_searchKeyword, b.Title, b.Author, b.Isbn, b.CallNumber, b.Category)))
        {
            FeaturedBooks.Add(book);
        }

        OnPropertyChanged(nameof(HasDueLoans));
        OnPropertyChanged(nameof(HasFeaturedBooks));
    }
}
