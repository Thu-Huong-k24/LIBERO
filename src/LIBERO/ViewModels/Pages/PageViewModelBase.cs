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

    /// <summary>Nội dung ô tìm kiếm trên cùng khi trang được mở/quay lại (trang đang giữ sẵn bộ lọc thì trả về bộ lọc đó).</summary>
    public virtual string InitialSearchText => string.Empty;

    public virtual void ApplySearch(string text)
    {
    }

    /// <summary>
    /// Trang có ô lọc riêng báo nội dung vừa gõ để ô tìm kiếm trên thanh trên cùng hiển thị theo
    /// (không kích hoạt lọc lần nữa).
    /// </summary>
    public event Action<string>? SearchTextPushed;

    protected void PushSearchText(string text) => SearchTextPushed?.Invoke(text);
}
