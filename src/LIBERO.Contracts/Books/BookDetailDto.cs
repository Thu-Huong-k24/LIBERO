namespace LIBERO.Contracts.Books;

/// <summary>Chi tiết đầu sách (UC-06 bước 2) và kết quả thêm/sửa sách (UC-13).</summary>
public sealed class BookDetailDto : BookSummaryDto
{
    public required int AuthorId { get; init; }

    public required int CategoryId { get; init; }

    public string? Publisher { get; init; }

    /// <summary>Giá sách (VNĐ) — cơ sở tính đền bù mất/hỏng (BR-06).</summary>
    public required decimal Price { get; init; }

    /// <summary>Vị trí trên kệ, ví dụ "Tầng 3 · A2".</summary>
    public string? ShelfLocation { get; init; }

    public string? Description { get; init; }

    /// <summary>false = đã vô hiệu hóa thay cho xóa cứng (BR-21).</summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// Sách đã nằm trong danh sách yêu thích của người đang đăng nhập (trái tim ở trang chi tiết, UC-08).
    /// null khi người gọi không phải Reader hoặc kết quả từ tra cứu của thủ thư.
    /// </summary>
    public bool? IsWishlisted { get; init; }

    /// <summary>
    /// Người đang đăng nhập đã mượn và trả sách này nên được đánh giá (BR-10). Prototype dùng để bật ô nhập
    /// ("Bạn chưa mượn và trả sách này"). Server vẫn kiểm tra lại khi gửi (409 REVIEW_NOT_ALLOWED).
    /// null khi người gọi không phải Reader.
    /// </summary>
    public bool? CanReview { get; init; }
}
