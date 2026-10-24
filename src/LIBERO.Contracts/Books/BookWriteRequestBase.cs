using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Các trường thư mục dùng chung khi thêm/sửa đầu sách (UC-13). Không dùng trực tiếp.
/// Tác giả và thể loại gửi theo TÊN (prototype nhập tác giả dạng text; thể loại chọn hoặc nhập mới;
/// import Excel cũng theo tên). Việc tìm-hoặc-tạo do server quyết định — xem mục "chờ xác nhận".
/// </summary>
public abstract class BookWriteRequestBase
{
    [StringLength(ValidationLimits.BookTitleMaxLength, MinimumLength = 1)]
    public required string Title { get; init; }

    [StringLength(ValidationLimits.AuthorNameMaxLength, MinimumLength = 1)]
    public required string AuthorName { get; init; }

    [StringLength(ValidationLimits.CategoryNameMaxLength, MinimumLength = 1)]
    public required string CategoryName { get; init; }

    [StringLength(ValidationLimits.PublisherMaxLength)]
    public string? Publisher { get; init; }

    public int? PublishYear { get; init; }

    /// <summary>Giá sách VNĐ, ≥ 0 (SDD Books.Price).</summary>
    [Range(0.0, double.MaxValue)]
    public required decimal Price { get; init; }

    [StringLength(ValidationLimits.CallNumberMaxLength)]
    public string? CallNumber { get; init; }

    [StringLength(ValidationLimits.ShelfLocationMaxLength)]
    public string? ShelfLocation { get; init; }

    public string? Description { get; init; }
}
