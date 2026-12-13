using System.Globalization;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reviews;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractPagedReviews = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Reviews.ReviewDto>;
using UiPagedReviews = LIBERO.Models.PagedResult<LIBERO.Models.BookReview>;

namespace LIBERO.Services.Api;

/// <summary>
/// BE-208: adapter <see cref="IReviewService"/> gọi <c>GET /api/books/{id}/reviews</c> (#30)
/// và <c>POST /api/books/{id}/reviews</c> (#31).
/// </summary>
public sealed class ApiReviewService(ApiClient api) : IReviewService
{
    public const int MaxPageSize = 100;

    private readonly ApiClient _api = api ?? throw new ArgumentNullException(nameof(api));

    public async Task<ServiceResult<UiPagedReviews>> GetReviewsAsync(
        string bookId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<UiPagedReviews>.Fail("Mã sách không hợp lệ.");

        var p = Math.Max(1, page);
        var ps = Math.Clamp(pageSize, 1, MaxPageSize);
        var path = $"api/books/{apiBookId.ToString(CultureInfo.InvariantCulture)}/reviews?page={p.ToString(CultureInfo.InvariantCulture)}&pageSize={ps.ToString(CultureInfo.InvariantCulture)}";

        var result = await _api.GetAsync<ContractPagedReviews>(path, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<UiPagedReviews>();

        var payload = result.Value!;
        if (payload.Items is null || payload.Page <= 0 || payload.PageSize <= 0 || payload.TotalCount < 0)
            return ServiceResult<UiPagedReviews>.Fail(ApiFailure.UnexpectedMessage);

        var items = payload.Items.Select(MapReview).ToList();
        return ServiceResult<UiPagedReviews>.Ok(new UiPagedReviews(items, payload.TotalCount, payload.Page, payload.PageSize));
    }

    public async Task<ServiceResult<BookReview>> SubmitReviewAsync(
        string bookId,
        int rating,
        string comment,
        CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<BookReview>.Fail("Mã sách không hợp lệ.");

        if (rating is < ValidationLimits.RatingMin or > ValidationLimits.RatingMax)
            return ValidationFail($"Số sao phải từ {ValidationLimits.RatingMin} đến {ValidationLimits.RatingMax}.");

        var trimmed = comment?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            return ValidationFail("Nhập nhận xét về cuốn sách.");
        if (trimmed.Length > ValidationLimits.ReviewCommentMaxLength)
            return ValidationFail($"Nhận xét tối đa {ValidationLimits.ReviewCommentMaxLength} ký tự.");

        var body = new CreateReviewRequest
        {
            Rating = rating,
            Comment = trimmed
        };

        var result = await _api.PostAsync<ReviewDto>(
            $"api/books/{apiBookId.ToString(CultureInfo.InvariantCulture)}/reviews",
            body,
            cancellationToken);

        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<BookReview>();

        return ServiceResult<BookReview>.Ok(MapReview(result.Value!), "Đã gửi đánh giá.");
    }

    public Task<ServiceResult<bool>> CanReviewAsync(
        string userId,
        string bookId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<bool>.Ok(false));

    private static ServiceResult<BookReview> ValidationFail(string message)
        => new(false, null, message) { ErrorCode = ApiErrorCodes.ValidationFailed };

    private static BookReview MapReview(ReviewDto dto) => new()
    {
        Id = ApiIds.ToUi(dto.ReviewId),
        BookId = ApiIds.ToUi(dto.BookId),
        ReaderName = string.IsNullOrWhiteSpace(dto.ReaderName) ? "Độc giả" : dto.ReaderName,
        Rating = dto.Rating,
        Comment = dto.Comment,
        CreatedAt = dto.CreatedAt.ToLocalTime().DateTime
    };
}
