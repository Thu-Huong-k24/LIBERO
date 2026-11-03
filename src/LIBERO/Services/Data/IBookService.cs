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

    /// <summary>Sách nổi bật: còn bản sao, đánh giá cao nhất trước.</summary>
    Task<IReadOnlyList<Book>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default);
}
