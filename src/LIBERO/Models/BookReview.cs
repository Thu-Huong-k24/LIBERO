namespace LIBERO.Models;

/// <summary>Một đánh giá/bình luận đầu sách (UC-09, BR-24).</summary>
public sealed class BookReview
{
    public required string Id { get; set; }
    public required string BookId { get; set; }
    public required string ReaderName { get; set; }
    public int Rating { get; set; }
    public required string Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}
