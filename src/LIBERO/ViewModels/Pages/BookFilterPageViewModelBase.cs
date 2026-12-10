using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Pages;

/// <summary>
/// Danh sách đầu sách có bộ lọc (từ khóa, thể loại, tình trạng tồn) và phân trang, dùng chung cho màn Tìm sách của độc giả và
/// Quản lý kho của thủ thư. Trước đây hai màn chép nguyên phần này (~70 dòng). Lớp con thêm việc riêng qua <see cref="LoadExtrasAsync"/>
/// (tải song song với danh sách) và <see cref="OnBooksLoaded"/>.
/// </summary>
public abstract class BookFilterPageViewModelBase : PagedPageViewModelBase
{
    private static readonly IReadOnlyList<FilterOption<StockStatus?>> StatusFilters = new[]
    {
        new FilterOption<StockStatus?>("Tất cả", null),
        new FilterOption<StockStatus?>("Sẵn sàng", StockStatus.Available),
        new FilterOption<StockStatus?>("Còn ít", StockStatus.Limited),
        new FilterOption<StockStatus?>("Hết sách", StockStatus.Unavailable)
    };

    private string _keyword;
    private FilterOption<string?> _selectedCategory = new("Tất cả thể loại", null);
    private FilterOption<StockStatus?> _selectedStatus = StatusFilters[0];
    private bool _categoriesLoaded;

    protected BookFilterPageViewModelBase(IBookService books, int pageSize, string? initialKeyword = null)
        : base(pageSize)
    {
        BookService = books;
        _keyword = initialKeyword ?? string.Empty;
        Categories = new ObservableCollection<FilterOption<string?>> { _selectedCategory };
        ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
    }

    protected IBookService BookService { get; }

    public override bool CanSearch => true;

    public override string InitialSearchText => _keyword;

    /// <summary>Ô tìm kiếm trên cùng gõ vào: cập nhật từ khóa của trang.</summary>
    public override void ApplySearch(string text) => SetKeyword(text, pushToShell: false);

    public ObservableCollection<FilterOption<string?>> Categories { get; }

    public IReadOnlyList<FilterOption<StockStatus?>> Statuses => StatusFilters;

    public ObservableCollection<Book> Books { get; } = new();

    public ICommand ClearFiltersCommand { get; }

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
                ResetPageAndReload();
        }
    }

    public FilterOption<StockStatus?> SelectedStatus
    {
        get => _selectedStatus;
        set
        {
            if (value != null && SetProperty(ref _selectedStatus, value))
                ResetPageAndReload();
        }
    }

    public override string ResultText => $"{TotalCount} đầu sách";

    /// <summary>Không có kết quả (đã tải xong, không lỗi).</summary>
    public bool IsEmpty => !IsLoading && !HasError && Books.Count == 0;

    public bool HasFilters => !string.IsNullOrWhiteSpace(_keyword) || _selectedCategory.Value != null || _selectedStatus.Value != null;

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    /// <summary>Truy vấn theo bộ lọc hiện tại (dùng cho xuất file: trang 1, cỡ trang lớn).</summary>
    protected BookQuery FilterQuery(int page, int pageSize) => new(_keyword, _selectedCategory.Value, _selectedStatus.Value, page, pageSize);

    /// <summary>Việc tải thêm của lớp con, chạy song song với danh sách sách (vd. thống kê kho).</summary>
    protected virtual Task LoadExtrasAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Sau khi danh sách và phần tải thêm xong.</summary>
    protected virtual void OnBooksLoaded() { }

    protected sealed override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!_categoriesLoaded)
        {
            foreach (var category in (await BookService.GetCategoriesAsync(cancellationToken)).ValueOrThrow())
                Categories.Add(new FilterOption<string?>(category, category));
            _categoriesLoaded = true;
        }

        var extrasTask = LoadExtrasAsync(cancellationToken);
        var pageTask = BookService.GetBooksAsync(FilterQuery(CurrentPageValue, PageSizeValue), cancellationToken);
        await Task.WhenAll(extrasTask, pageTask);
        cancellationToken.ThrowIfCancellationRequested();

        var result = pageTask.Result.ValueOrThrow();
        Books.Clear();
        foreach (var book in result.Items)
            Books.Add(book);

        ApplyPageResult(result.Page, result.TotalCount);
        OnPropertyChanged(nameof(HasFilters));
        OnBooksLoaded();
    }

    private void SetKeyword(string? value, bool pushToShell)
    {
        value ??= string.Empty;
        if (_keyword == value)
            return;

        _keyword = value;
        OnPropertyChanged(nameof(Keyword));
        if (pushToShell)
            PushSearchText(value);

        ResetPageAndReload();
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
