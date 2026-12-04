using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Tra cứu sách của Độc giả: từ khóa, thể loại, trạng thái, chuyển lưới/bảng, phân trang. Lọc và phân trang do
/// IBookService thực hiện (ở bản thật sẽ là máy chủ). Ô tìm kiếm trên thanh trên cùng đồng bộ với ô từ khóa của trang.
/// </summary>
public sealed class BrowseBooksViewModel : AsyncPageViewModelBase
{
    private static readonly IReadOnlyList<FilterOption<StockStatus?>> StatusFilters = new[]
    {
        new FilterOption<StockStatus?>("Tất cả", null),
        new FilterOption<StockStatus?>("Sẵn sàng", StockStatus.Available),
        new FilterOption<StockStatus?>("Còn ít", StockStatus.Limited),
        new FilterOption<StockStatus?>("Hết sách", StockStatus.Unavailable)
    };

    private readonly IBookService _books;
    private readonly INavigationService _navigation;

    private string _keyword;
    private FilterOption<string?> _selectedCategory = new("Tất cả thể loại", null);
    private FilterOption<StockStatus?> _selectedStatus = StatusFilters[0];
    private int _viewMode;
    private int _currentPage = 1;
    private int _pageSize = 4;
    private int _totalCount;
    private bool _categoriesLoaded;

    public BrowseBooksViewModel(IBookService books, INavigationService navigation, string? initialKeyword)
    {
        _books = books;
        _navigation = navigation;
        _keyword = initialKeyword ?? string.Empty;

        Categories = new ObservableCollection<FilterOption<string?>> { _selectedCategory };
        ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
        OpenBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is Book book)
            {
                _navigation.Navigate(AppRoute.BookDetail, book.Id);
            }
        });

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc sách: tên, tác giả, ISBN...";

    public override bool CanSearch => true;

    public override string InitialSearchText => _keyword;

    /// <summary>Ô tìm kiếm trên cùng gõ vào: cập nhật từ khóa của trang.</summary>
    public override void ApplySearch(string text) => SetKeyword(text, pushToShell: false);

    public ObservableCollection<FilterOption<string?>> Categories { get; }

    public IReadOnlyList<FilterOption<StockStatus?>> Statuses => StatusFilters;

    public ObservableCollection<Book> Books { get; } = new();

    public ICommand ClearFiltersCommand { get; }

    public ICommand OpenBookCommand { get; }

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

    /// <summary>0 = lưới thẻ, 1 = bảng.</summary>
    public int ViewMode
    {
        get => _viewMode;
        set
        {
            if (SetProperty(ref _viewMode, Math.Clamp(value, 0, 1)))
            {
                OnPropertyChanged(nameof(IsGridView));
                OnPropertyChanged(nameof(IsListView));
            }
        }
    }

    public bool IsGridView => ViewMode == 0;

    public bool IsListView => ViewMode == 1;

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

    /// <summary>Không có kết quả (đã tải xong, không lỗi).</summary>
    public bool IsEmpty => !IsLoading && !HasError && Books.Count == 0;

    public bool HasFilters => !string.IsNullOrWhiteSpace(_keyword) || _selectedCategory.Value != null || _selectedStatus.Value != null;

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!_categoriesLoaded)
        {
            var categories = (await _books.GetCategoriesAsync(cancellationToken)).ValueOrThrow();
            foreach (var category in categories)
            {
                Categories.Add(new FilterOption<string?>(category, category));
            }

            _categoriesLoaded = true;
        }

        var query = new BookQuery(_keyword, _selectedCategory.Value, _selectedStatus.Value, _currentPage, _pageSize);
        var result = (await _books.GetBooksAsync(query, cancellationToken)).ValueOrThrow();
        cancellationToken.ThrowIfCancellationRequested();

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

        OnPropertyChanged(nameof(HasFilters));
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
