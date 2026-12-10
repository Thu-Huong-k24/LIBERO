namespace LIBERO.ViewModels.Pages;

/// <summary>
/// Trang danh sách có phân trang phía server: <see cref="CurrentPage"/>, <see cref="PageSize"/>, <see cref="TotalCount"/> và cách tải lại.
/// Trước đây bốn ViewModel (tìm sách, quản lý sách, quản lý người dùng, nhật ký Audit) chép nguyên khối này (~40 dòng mỗi nơi).
/// <list type="bullet">
/// <item>Đổi trang: tải lại trang đó.</item>
/// <item>Đổi cỡ trang hoặc bộ lọc (<see cref="ResetPageAndReload"/>): về trang 1 rồi tải lại.</item>
/// <item>Sau khi tải (<see cref="ApplyPageResult"/>): cập nhật tổng và đồng bộ trang thật máy chủ trả về (trang vượt quá bị kéo về trang cuối).</item>
/// </list>
/// </summary>
public abstract class PagedPageViewModelBase : AsyncPageViewModelBase
{
    private int _totalCount;

    protected PagedPageViewModelBase(int pageSize)
    {
        PageSizeValue = pageSize;
    }

    /// <summary>Trang hiện tại (từ 1), dùng khi dựng truy vấn.</summary>
    protected int CurrentPageValue { get; private set; } = 1;

    /// <summary>Cỡ trang hiện tại, dùng khi dựng truy vấn.</summary>
    protected int PageSizeValue { get; private set; }

    public int CurrentPage
    {
        get => CurrentPageValue;
        set
        {
            if (CurrentPageValue == value)
                return;
            CurrentPageValue = value;
            OnPropertyChanged();
            StartLoad();
        }
    }

    public int PageSize
    {
        get => PageSizeValue;
        set
        {
            if (PageSizeValue == value)
                return;
            PageSizeValue = value;
            OnPropertyChanged();
            ResetPageAndReload();
        }
    }

    public int TotalCount
    {
        get => _totalCount;
        private set
        {
            if (SetProperty(ref _totalCount, value))
                OnPropertyChanged(nameof(ResultText));
        }
    }

    /// <summary>Dòng tổng hiển thị trên đầu danh sách, ví dụ "12 đầu sách".</summary>
    public abstract string ResultText { get; }

    /// <summary>Về trang 1 và tải lại (đổi bộ lọc, từ khóa, cỡ trang).</summary>
    protected void ResetPageAndReload()
    {
        CurrentPageValue = 1;
        OnPropertyChanged(nameof(CurrentPage));
        StartLoad();
    }

    /// <summary>Ghi tổng số dòng và trang thật mà máy chủ/mock trả về (không kích hoạt tải lại).</summary>
    protected void ApplyPageResult(int page, int totalCount)
    {
        TotalCount = totalCount;
        if (CurrentPageValue != page)
        {
            CurrentPageValue = page;
            OnPropertyChanged(nameof(CurrentPage));
        }
    }
}
