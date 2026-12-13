using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Dịch vụ đọc và gửi đánh giá đầu sách (BE-208, UC-09, BR-10, BR-24).</summary>
public interface IReviewService
{
    Task<ServiceResult<PagedResult<BookReview>>> GetReviewsAsync(
        string bookId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<BookReview>> SubmitReviewAsync(
        string bookId,
        int rating,
        string comment,
        CancellationToken cancellationToken = default);

    /// <summary>Kiểm tra độc giả có đủ điều kiện viết đánh giá ở chế độ mock/fallback khi <see cref="Book.CanReview"/> chưa có giá trị.</summary>
    Task<ServiceResult<bool>> CanReviewAsync(
        string userId,
        string bookId,
        CancellationToken cancellationToken = default);
}
