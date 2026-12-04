using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Testing;

/// <summary>Một mẫu bìa hiển thị trong trang thử nghiệm.</summary>
public sealed record CoverSample(string Title, string Author, BookCoverStyle Style);

/// <summary>
/// Trang thử nghiệm bộ control dữ liệu (Giai đoạn 4), chỉ có ở bản demo (mở từ trang placeholder).
/// Dùng các dịch vụ mock như màn hình thật sẽ dùng: tải bất đồng bộ, lọc bằng ô tìm kiếm trên cùng,
/// phân trang, trạng thái đang tải và trạng thái rỗng. Không phải màn hình nghiệp vụ.
/// </summary>
public sealed class DataControlsGalleryViewModel : PageViewModelBase
{
    private static readonly CultureInfo Vietnamese = new("vi-VN");

    private readonly IBookService _books;
    private readonly ILoanService _loans;
    private readonly IUserService _users;
    private readonly IToastService _toasts;

    private CancellationTokenSource? _loadCancellation;
    private string _keyword = string.Empty;
    private int _selectedTab;
    private int _currentPage = 1;
    private int _pageSize = 4;
    private int _totalBooks;
    private bool _isLoading;

    private string _totalTitlesText = "-";
    private string _availableCopiesText = "-";
    private string _activeLoansText = "-";
    private string _overdueLoansText = "-";
    private string _finesText = "-";
    private string _lockedUsersText = "-";

    public DataControlsGalleryViewModel(IBookService books, ILoanService loans, IUserService users, IToastService toasts)
    {
        _books = books;
        _loans = loans;
        _users = users;
        _toasts = toasts;

        OpenBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is Book book)
            {
                _toasts.Show($"Đã chọn “{book.Title}”. Trang chi tiết sách sẽ có ở Giai đoạn 5.", ToastKind.Info, "BookCard");
            }
        });

        _ = RunSafeAsync(LoadSummariesAsync);
        _ = RunSafeAsync(ReloadAsync);
    }

    public override string SearchPlaceholder => "Lọc sách, lượt mượn hoặc người dùng...";

    public override bool CanSearch => true;

    public override void ApplySearch(string text)
    {
        _keyword = text ?? string.Empty;
        _currentPage = 1;
        OnPropertyChanged(nameof(CurrentPage));
        _ = RunSafeAsync(ReloadAsync);
    }

    public IReadOnlyList<CoverSample> CoverSamples { get; } = new[]
    {
        new CoverSample("Introduction to Algorithms", "Thomas H. Cormen", BookCoverStyle.Algorithms),
        new CoverSample("Clean Architecture", "Robert C. Martin", BookCoverStyle.Architecture),
        new CoverSample("AI: A Modern Approach", "Stuart Russell", BookCoverStyle.ArtificialIntelligence),
        new CoverSample("Database System Concepts", "A. Silberschatz", BookCoverStyle.Database),
        new CoverSample("Giáo trình Kinh tế vi mô", "Nguyễn Văn Ngọc", BookCoverStyle.Economics),
        new CoverSample("Operating System Concepts", "A. Silberschatz", BookCoverStyle.OperatingSystems),
        new CoverSample("Computer Networking", "James F. Kurose", BookCoverStyle.Networking),
        new CoverSample("Đại cương văn hóa Việt Nam", "Trần Ngọc Thêm", BookCoverStyle.Culture),
        new CoverSample("Sách mới thêm", "Tác giả mẫu", BookCoverStyle.Generic)
    };

    public ObservableCollection<Book> Books { get; } = new();

    public ObservableCollection<Loan> Loans { get; } = new();

    public ObservableCollection<LibraryUser> Users { get; } = new();

    public ICommand OpenBookCommand { get; }

    /// <summary>0 = Sách, 1 = Lượt mượn, 2 = Người dùng.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (SetProperty(ref _selectedTab, value))
            {
                OnPropertyChanged(nameof(IsBooksTab));
                OnPropertyChanged(nameof(IsLoansTab));
                OnPropertyChanged(nameof(IsUsersTab));
                OnPropertyChanged(nameof(IsEmpty));
                _ = RunSafeAsync(ReloadAsync);
            }
        }
    }

    public bool IsBooksTab => SelectedTab == 0;
    public bool IsLoansTab => SelectedTab == 1;
    public bool IsUsersTab => SelectedTab == 2;

    public int CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, value))
            {
                _ = RunSafeAsync(ReloadAsync);
            }
        }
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
                _ = RunSafeAsync(ReloadAsync);
            }
        }
    }

    public int TotalBooks
    {
        get => _totalBooks;
        private set => SetProperty(ref _totalBooks, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    /// <summary>Tab hiện tại không có dòng nào (và không đang tải) thì hiện trạng thái rỗng.</summary>
    public bool IsEmpty => !IsLoading && (SelectedTab switch
    {
        0 => Books.Count == 0,
        1 => Loans.Count == 0,
        _ => Users.Count == 0
    });

    public string TotalTitlesText { get => _totalTitlesText; private set => SetProperty(ref _totalTitlesText, value); }
    public string AvailableCopiesText { get => _availableCopiesText; private set => SetProperty(ref _availableCopiesText, value); }
    public string ActiveLoansText { get => _activeLoansText; private set => SetProperty(ref _activeLoansText, value); }
    public string OverdueLoansText { get => _overdueLoansText; private set => SetProperty(ref _overdueLoansText, value); }
    public string FinesText { get => _finesText; private set => SetProperty(ref _finesText, value); }
    public string LockedUsersText { get => _lockedUsersText; private set => SetProperty(ref _lockedUsersText, value); }

    private async Task LoadSummariesAsync()
    {
        var stock = (await _books.GetStockSummaryAsync()).ValueOrThrow();
        var loans = (await _loans.GetSummaryAsync()).ValueOrThrow();
        var users = (await _users.GetSummaryAsync()).ValueOrThrow();

        TotalTitlesText = stock.TotalTitles.ToString(Vietnamese);
        AvailableCopiesText = $"{stock.AvailableCopies} / {stock.TotalCopies}";
        ActiveLoansText = loans.ActiveLoans.ToString(Vietnamese);
        OverdueLoansText = loans.OverdueLoans.ToString(Vietnamese);
        FinesText = string.Format(Vietnamese, "{0:N0} ₫", loans.TotalFines);
        LockedUsersText = $"{users.LockedUsers} / {users.TotalUsers}";
    }

    private async Task ReloadAsync()
    {
        _loadCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;
        var token = cancellation.Token;

        IsLoading = true;
        try
        {
            switch (SelectedTab)
            {
                case 0:
                {
                    var result = (await _books.GetBooksAsync(new BookQuery(_keyword, null, null, _currentPage, _pageSize), token)).ValueOrThrow();
                    token.ThrowIfCancellationRequested();
                    Replace(Books, result.Items);
                    TotalBooks = result.TotalCount;
                    if (_currentPage != result.Page)
                    {
                        _currentPage = result.Page;
                        OnPropertyChanged(nameof(CurrentPage));
                    }

                    break;
                }

                case 1:
                {
                    var result = (await _loans.GetLoansAsync(new LoanQuery(_keyword), token)).ValueOrThrow();
                    token.ThrowIfCancellationRequested();
                    Replace(Loans, result.Items);
                    break;
                }

                default:
                {
                    var result = (await _users.GetUsersAsync(new UserQuery(_keyword), token)).ValueOrThrow();
                    token.ThrowIfCancellationRequested();
                    Replace(Users, result.Items);
                    break;
                }
            }
        }
        finally
        {
            if (ReferenceEquals(_loadCancellation, cancellation))
            {
                IsLoading = false;
            }
        }
    }

    private static void Replace<T>(ObservableCollection<T> target, IReadOnlyList<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    private async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            // Một lần tải mới thay thế lần tải cũ: bình thường
        }
        catch (Exception ex)
        {
            _toasts.Show("Không tải được dữ liệu mẫu: " + ex.Message, ToastKind.Danger);
        }
    }
}
