using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>
/// Truy cập danh mục sách. Hiện chỉ có bản mock (MockBookService); khi backend sẵn sàng sẽ thêm bản gọi API.
/// Lọc, sắp xếp và phân trang nên thực hiện ở máy chủ (danh mục có 10-20 nghìn sách).
/// </summary>
public interface IBookService
{
    Task<ServiceResult<PagedResult<Book>>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default);

    Task<ServiceResult<Book?>> GetBookAsync(string id, CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<string>>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<BookStockSummary>> GetStockSummaryAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<Book?>> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Sách có số bản khả dụng không quá <paramref name="maxAvailable"/> (sắp hết kho), ít nhất trước.</summary>
    Task<ServiceResult<IReadOnlyList<Book>>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default);

    /// <summary>Thêm đầu sách mới cùng số bản nhập (UC-13). Kiểm tra bắt buộc và trùng ISBN.</summary>
    Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Sửa thông tin sách; draft.Copies là số bản nhập thêm (có thể 0).</summary>
    Task<ServiceResult<Book>> UpdateBookAsync(string bookId, BookDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Tải ảnh bìa cho đầu sách (BR-22: JPG/PNG/WEBP, tối đa 5 MB).</summary>
    Task<ServiceResult<Book>> UploadCoverAsync(string bookId, string filePath, CancellationToken cancellationToken = default);

    /// <summary>Nhập thêm bản sao cho sách đã có: sinh mã vạch liên tục cho từng bản (BR-19), khả dụng và tổng cùng tăng (BR-08/09).</summary>
    Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default);

    /// <summary>Nhập thêm bản sao với mã vạch bắt đầu chỉ định (kết nối API thật; mock bỏ qua mã bắt đầu nếu null).</summary>
    Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, string? startBarcode, CancellationToken cancellationToken = default);

    /// <summary>Các bản sao vật lý của một đầu sách (kèm trạng thái và mã vạch).</summary>
    Task<ServiceResult<IReadOnlyList<BookCopy>>> GetCopiesAsync(string bookId, CancellationToken cancellationToken = default);

    /// <summary>Tra bản sao theo MÃ VẠCH bản sao (BR-19). ISBN và mã đầu sách không khớp bản sao nào.</summary>
    Task<ServiceResult<ScannedCopy?>> FindCopyAsync(string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Thủ thư báo bản sao Hỏng/Mất (Unavailable) hoặc khôi phục Tốt. Không đổi được bản đang mượn hoặc đang giữ chỗ
    /// (phải xử lý qua trả sách / hủy đặt giữ trước).
    /// </summary>
    Task<ServiceResult<BookCopy>> SetCopyConditionAsync(string barcode, CopyCondition condition, string note, CancellationToken cancellationToken = default);

    /// <summary>Đổi vị trí và ghi chú của một bản sao (quản lý bản sao).</summary>
    Task<ServiceResult<BookCopy>> UpdateCopyAsync(string barcode, string location, string note, CancellationToken cancellationToken = default);

    /// <summary>Sách nổi bật: còn bản sao, đánh giá cao nhất trước.</summary>
    Task<ServiceResult<IReadOnlyList<Book>>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default);
}
