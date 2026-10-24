namespace LIBERO.Contracts.Reviews;

/// <summary>Một đánh giá hiển thị trong chi tiết sách (UC-09 bước 2: tên, số sao, nội dung, ngày).</summary>
public sealed class ReviewDto
{
    public required int ReviewId { get; init; }

    public required int BookId { get; init; }

    /// <summary>Tên người đánh giá. Không trả Email/IdentityNumber của người khác.</summary>
    public required string ReaderName { get; init; }

    public required int Rating { get; init; }

    public required string Comment { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
