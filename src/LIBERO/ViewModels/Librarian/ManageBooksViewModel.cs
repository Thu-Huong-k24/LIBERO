using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.ViewModels.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Quản lý kho sách (UC-13): số liệu tồn kho, lọc theo tên/ISBN/tác giả, thể loại, tình trạng tồn kho (BR-08), phân trang,
/// mở trang Thêm/Sửa sách và xuất CSV theo bộ lọc hiện tại. Chỉ là màn hình kho và bản sao; không xóa sách (sách đã có
/// lịch sử mượn không được xóa) và chưa có Import Excel (cần thư viện đọc Excel).
/// </summary>
public sealed class ManageBooksViewModel : AsyncPageViewModelBase
{
    private static readonly IReadOnlyList<FilterOption<StockStatus?>> StatusFilters = new[]
    {
        new FilterOption<StockStatus?>("Tất cả", null),
        new FilterOption<StockStatus?>("Sẵn sàng", StockStatus.Available),
        new FilterOption<StockStatus?>("Còn ít", StockStatus.Limited),
        new FilterOption<StockStatus?>("Hết sách", StockStatus.Unavailable)
    };

    private readonly IBookService _books;
    private readonly IBookExportService _export;
    private readonly IFileDialogService _files;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogs;

    private string _keyword = string.Empty;
    private FilterOption<string?> _selectedCategory = new("Tất cả thể loại", null);
    private FilterOption<StockStatus?> _selectedStatus = StatusFilters[0];
    private int _currentPage = 1;
    private int _pageSize = 8;
    private int _totalCount;
    private bool _categoriesLoaded;
    private BookStockSummary _summary = new(0, 0, 0);

    public ManageBooksViewModel(
        IBookService books,
        IBookExportService export,
        IFileDialogService files,
        IToastService toasts,
        INavigationService navigation,
        IDialogService dialogs)
    {
        _dialogs = dialogs;
        _books = books;
        _export = export;
        _files = files;
        _toasts = toasts;
        _navigation = navigation;

        Categories = new ObservableCollection<FilterOption<string?>> { _selectedCategory };
        AddBookCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.AddEditBook));
        EditBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is Book book)
            {
                _navigation.Navigate(AppRoute.AddEditBook, book.Id);
            }
        });
        ManageCopiesCommand = new AsyncRelayCommand(ManageCopiesAsync);
        ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
        ExportCommand = new AsyncRelayCommand(ExportAsync);

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc kho: tên sách, ISBN, tác giả...";

    public override bool CanSearch => true;

    public override string InitialSearchText => _keyword;

    public override void ApplySearch(string text) => SetKeyword(text, pushToShell: false);

    public ObservableCollection<FilterOption<string?>> Categories { get; }

    public IReadOnlyList<FilterOption<StockStatus?>> Statuses => StatusFilters;

    public ObservableCollection<Book> Books { get; } = new();

    public ICommand AddBookCommand { get; }
    public ICommand EditBookCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    /// <summary>Mở hộp thoại bản sao của một đầu sách; tải lại danh sách khi đóng vì tồn kho có thể đã đổi.</summary>
    public ICommand ManageCopiesCommand { get; }
    public ICommand ExportCommand { get; }

    public string Keyword
    {
        get => _keyword;
        set => SetKeyword(value, pushToShell: true);
    }

    public FilterOption<string?> SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (value != null && SetProperty(ref _selectedCategory, value))
            {
                ResetPageAndReload();
            }
        }
    }

    public FilterOption<StockStatus?> SelectedStatus
    {
        get => _selectedStatus;
        set
        {
            if (value != null && SetProperty(ref _selectedStatus, value))
            {
                ResetPageAndReload();
            }
        }
    }

    public int CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, value))
            {
                StartLoad();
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
                StartLoad();
            }
        }
    }

    public int TotalCount
    {
        get => _totalCount;
        private set
        {
            if (SetProperty(ref _totalCount, value))
            {
                OnPropertyChanged(nameof(ResultText));
            }
        }
    }

    public string ResultText => $"{TotalCount} đầu sách";

    public string TitlesText => _summary.TotalTitles.ToString();

    public string TotalCopiesText => _summary.TotalCopies.ToString();

    public string AvailableCopiesText => _summary.AvailableCopies.ToString();

    /// <summary>Bản đang được mượn hoặc đặt giữ (không tính bản hỏng/mất).</summary>
    public string InUseCopiesText => (_summary.BorrowedCopies + _summary.ReservedCopies).ToString();

    public bool IsEmpty => !IsLoading && !HasError && Books.Count == 0;

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!_categoriesLoaded)
        {
            foreach (var category in (await _books.GetCategoriesAsync(cancellationToken)).ValueOrThrow())
            {
                Categories.Add(new FilterOption<string?>(category, category));
            }

            _categoriesLoaded = true;
        }

        var summaryTask = _books.GetStockSummaryAsync(cancellationToken);
        var pageTask = _books.GetBooksAsync(new BookQuery(_keyword, _selectedCategory.Value, _selectedStatus.Value, _currentPage, _pageSize), cancellationToken);
        await Task.WhenAll(summaryTask, pageTask);
        cancellationToken.ThrowIfCancellationRequested();

        _summary = summaryTask.Result.ValueOrThrow();
        var result = pageTask.Result.ValueOrThrow();

        Books.Clear();
        foreach (var book in result.Items)
        {
            Books.Add(book);
        }

        TotalCount = result.TotalCount;
        if (_currentPage != result.Page)
        {
            _currentPage = result.Page;
            OnPropertyChanged(nameof(CurrentPage));
        }

        OnPropertyChanged(nameof(TitlesText));
        OnPropertyChanged(nameof(TotalCopiesText));
        OnPropertyChanged(nameof(AvailableCopiesText));
        OnPropertyChanged(nameof(InUseCopiesText));
    }

    private async Task ExportAsync(object? parameter)
    {
        var path = _files.PickSaveCsv($"kho-sach-{DateTime.Now:yyyyMMdd}.csv");
        if (path == null)
        {
            return;
        }

        // Xuất theo bộ lọc hiện tại, không phân trang
        var query = await _books.GetBooksAsync(new BookQuery(_keyword, _selectedCategory.Value, _selectedStatus.Value, 1, int.MaxValue));
        if (!query.Success)
        {
            _toasts.Show(query.Message ?? "Không tải được dữ liệu để xuất.", ToastKind.Danger, "Xuất dữ liệu");
            return;
        }

        var result = await _export.ExportCsvAsync(query.Value!.Items, path);
        _toasts.Show(
            result.Message ?? (result.Success ? "Đã xuất file." : "Không thể xuất file."),
            result.Success ? ToastKind.Success : ToastKind.Danger,
            "Xuất dữ liệu");
    }

    private async Task ManageCopiesAsync(object? parameter)
    {
        if (parameter is not Book book)
        {
            return;
        }

        await _dialogs.ShowAsync(new BookCopiesDialogViewModel(_books, _toasts, book));
        StartLoad();
    }

    private void SetKeyword(string? value, bool pushToShell)
    {
        value ??= string.Empty;
        if (_keyword == value)
        {
            return;
        }

        _keyword = value;
        OnPropertyChanged(nameof(Keyword));
        if (pushToShell)
        {
            PushSearchText(value);
        }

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
        _selectedCategory = Categories[0];
        _selectedStatus = StatusFilters[0];
        OnPropertyChanged(nameof(Keyword));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(SelectedStatus));
        PushSearchText(string.Empty);
        ResetPageAndReload();
    }
}
