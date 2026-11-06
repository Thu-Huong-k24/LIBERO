using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>
/// Truy cập danh mục sách. Hiện chỉ có bản mock (MockBookService); khi backend sẵn sàng sẽ thêm bản gọi API.
/// Lọc, sắp xếp và phân trang nên thực hiện ở máy chủ (danh mục có 10-20 nghìn sách).
/// </summary>
public interface IBookService
{
    Task<PagedResult<Book>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default);

    Task<Book?> GetBookAsync(string id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<BookStockSummary> GetStockSummaryAsync(CancellationToken cancellationToken = default);

    Task<Book?> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Sách có số bản khả dụng không quá <paramref name="maxAvailable"/> (sắp hết kho), ít nhất trước.</summary>
    Task<IReadOnlyList<Book>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default);

    /// <summary>Thêm đầu sách mới cùng số bản nhập (UC-13). Kiểm tra bắt buộc và trùng ISBN.</summary>
    Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Sửa thông tin sách; draft.Copies là số bản nhập thêm (có thể 0).</summary>
    Task<ServiceResult<Book>> UpdateBookAsync(string bookId, BookDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Nhập thêm bản sao cho sách đã có (khả dụng và tổng cùng tăng, BR-08/09).</summary>
    Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default);

    /// <summary>Sách nổi bật: còn bản sao, đánh giá cao nhất trước.</summary>
    Task<IReadOnlyList<Book>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default);
}
