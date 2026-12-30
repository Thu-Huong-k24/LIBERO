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
using LIBERO.ViewModels.Reader;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Tổng quan Thủ thư: lời chào, 4 thẻ số liệu (lượt mượn / trả hôm nay, đơn giữ chờ xác nhận, sách quá hạn), thao tác nhanh,
/// đơn đặt giữ chờ xác nhận và sách sắp hết kho. Mọi số liệu tính từ dữ liệu mock hiện hành nên khớp với các màn hình khác
/// và đổi theo khi thủ thư thao tác; "hôm nay" là ngày của đồng hồ mock (_clock.Now).
/// </summary>
public sealed class LibrarianDashboardViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private const int LowStockThreshold = 3;

    private readonly IBookService _books;
    private readonly ILoanService _loans;
    private readonly IReservationService _reservations;
    private readonly ISessionContext _session;
    private readonly INavigationService _navigation;

    private string _searchKeyword = string.Empty;
    private List<ReservationRowViewModel> _allPendingRows = new();
    private List<Book> _allLowStockBooks = new();
    private int _borrowedToday;
    private int _returnedToday;
    private int _pending;
    private int _overdue;

    public LibrarianDashboardViewModel(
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

        GoBorrowCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.Desk, 0));
        GoReturnCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.Desk, 1));
        GoQueueCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.Desk, 2));
        GoAddBookCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.AddEditBook));
        GoReportsCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.Reports));
        EditBookCommand = new RelayCommand(parameter =>
        {
            var bookId = parameter switch
            {
                Book book => book.Id,
                ReservationRowViewModel row => row.Book.Id,
                _ => null
            };

            if (bookId != null)
            {
                _navigation.Navigate(AppRoute.AddEditBook, bookId);
            }
        });

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc đơn chờ xác nhận hoặc sách sắp hết...";
    public override bool CanSearch => true;
    public override string InitialSearchText => _searchKeyword;
    public override void ApplySearch(string text)
    {
        text ??= string.Empty;
        if (_searchKeyword == text) return;
        _searchKeyword = text;
        ApplyFilter();
    }

    public ObservableCollection<ReservationRowViewModel> PendingRows { get; } = new();

    public ObservableCollection<Book> LowStockBooks { get; } = new();

    public ICommand GoBorrowCommand { get; }
    public ICommand GoReturnCommand { get; }
    public ICommand GoQueueCommand { get; }
    public ICommand GoAddBookCommand { get; }
    public ICommand GoReportsCommand { get; }

    /// <summary>Bí danh để ô sách dùng chung (BookCellTemplate) mở trang sửa sách.</summary>
    public ICommand OpenBookCommand => EditBookCommand;

    /// <summary>Tham số: Book hoặc dòng đơn đặt giữ; mở trang sửa sách tương ứng.</summary>
    public ICommand EditBookCommand { get; }

    public string Greeting => $"Xin chào, {_session.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Last()}.";

    public string HeroText => $"Có {_pending} đơn đặt giữ đang chờ xác nhận và {_overdue} sách quá hạn cần theo dõi.";

    public string BorrowedTodayText => _borrowedToday.ToString();

    public string ReturnedTodayText => _returnedToday.ToString();

    public string PendingText => _pending.ToString();

    public string OverdueText => _overdue.ToString();

    public BadgeKind PendingTone => _pending > 0 ? BadgeKind.Warning : BadgeKind.Success;

    public BadgeKind OverdueTone => _overdue > 0 ? BadgeKind.Danger : BadgeKind.Success;

    public bool HasPending => PendingRows.Count > 0;

    public bool HasLowStock => LowStockBooks.Count > 0;

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var summaryTask = _loans.GetSummaryAsync(cancellationToken);
        var reservationsTask = _reservations.GetAllReservationsAsync(new ReservationQuery(), cancellationToken);
        var lowStockTask = _books.GetLowStockBooksAsync(LowStockThreshold, cancellationToken);
        await Task.WhenAll(summaryTask, reservationsTask, lowStockTask);
        cancellationToken.ThrowIfCancellationRequested();

        var summary = summaryTask.Result.ValueOrThrow();
        _borrowedToday = summary.BorrowedToday;
        _returnedToday = summary.ReturnedToday;
        _overdue = summary.OverdueLoans;

        var now = _clock.Now;
        var pending = reservationsTask.Result.ValueOrThrow()
            .Where(r => r.Status == ReservationStatus.Pending)
            .Select(r => new ReservationRowViewModel(r, now))
            .ToList();
        _pending = pending.Count;

        _allPendingRows = pending;
        _allLowStockBooks = lowStockTask.Result.ValueOrThrow().ToList();
        ApplyFilter();

        OnPropertyChanged(nameof(HeroText));
        OnPropertyChanged(nameof(BorrowedTodayText));
        OnPropertyChanged(nameof(ReturnedTodayText));
        OnPropertyChanged(nameof(PendingText));
        OnPropertyChanged(nameof(OverdueText));
        OnPropertyChanged(nameof(PendingTone));
        OnPropertyChanged(nameof(OverdueTone));
    }

    private void ApplyFilter()
    {
        var pendingSource = string.IsNullOrWhiteSpace(_searchKeyword)
            ? _allPendingRows.Take(5)
            : _allPendingRows.Where(r => TextSearch.MatchesAny(_searchKeyword, r.Id, r.UserName, r.Title, r.Book.Author, r.Book.Isbn));
        PendingRows.Clear();
        foreach (var row in pendingSource)
        {
            PendingRows.Add(row);
        }

        LowStockBooks.Clear();
        foreach (var book in _allLowStockBooks.Where(b => TextSearch.MatchesAny(_searchKeyword, b.Title, b.Author, b.Isbn, b.CallNumber, b.Category)))
        {
            LowStockBooks.Add(book);
        }

        OnPropertyChanged(nameof(HasPending));
        OnPropertyChanged(nameof(HasLowStock));
    }
}
