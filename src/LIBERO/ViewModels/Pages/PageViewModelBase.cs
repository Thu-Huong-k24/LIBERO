using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Pages;

/// <summary>
/// Trang có thể lọc nội dung bằng ô tìm kiếm trên thanh trên cùng (lọc theo màn hình đang mở).
/// </summary>
public interface ISearchablePage
{
    string SearchPlaceholder { get; }

    bool CanSearch { get; }

    void ApplySearch(string text);
}

/// <summary>Lớp cơ sở của ViewModel mọi màn hình. Mặc định: không có danh sách để lọc.</summary>
public abstract class PageViewModelBase : ViewModelBase, ISearchablePage
{
    public virtual string SearchPlaceholder => "Màn hình này không có danh sách để lọc";

    public virtual bool CanSearch => false;

    public virtual void ApplySearch(string text)
    {
    }
}
