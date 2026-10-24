using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Books;

/// <summary>Tìm kiếm / lọc đầu sách (UC-05 bước 2 và 4).</summary>
public sealed class BookSearchQuery : PagedQuery
{
    /// <summary>Từ khóa: tên sách, tác giả, ISBN, ký hiệu. Server so khớp không phân biệt hoa/thường, dấu; ISBN bỏ qua dấu gạch.</summary>
    public string? Query { get; set; }

    /// <summary>Lọc theo thể loại. UC-05 ghi "category=..." mà chưa nói là id hay tên — ĐỀ XUẤT dùng id.</summary>
    public int? CategoryId { get; set; }

    /// <summary>Lọc theo trạng thái hiển thị (BR-08).</summary>
    public BookAvailabilityStatus? Status { get; set; }
}
