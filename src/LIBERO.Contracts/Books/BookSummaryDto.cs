namespace LIBERO.Contracts.Books;

/// <summary>Một dòng/thẻ sách trong danh mục (UC-05 bước 5): bìa, tên, tác giả, trạng thái, "x / y bản sao".</summary>
public class BookSummaryDto
{
    public required int BookId { get; init; }

    public required string Title { get; init; }

    public required string Isbn { get; init; }

    public required string AuthorName { get; init; }

    public required string CategoryName { get; init; }

    public int? PublishYear { get; init; }

    /// <summary>Ký hiệu phân loại, ví dụ "004.15 COR".</summary>
    public string? CallNumber { get; init; }

    public string? CoverImageUrl { get; init; }

    public required int TotalCopies { get; init; }

    /// <summary>Số bản khả dụng N (BR-09): 0 ≤ N ≤ TotalCopies.</summary>
    public required int AvailableCopies { get; init; }

    public required BookAvailabilityStatus AvailabilityStatus { get; init; }

    /// <summary>Điểm đánh giá trung bình 0.0–5.0 (SDD Books.RatingAverage).</summary>
    public required decimal RatingAverage { get; init; }
}
