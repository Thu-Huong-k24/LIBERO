using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Reviews;

/// <summary>
/// Gửi đánh giá (UC-09, BR-24, SDD "POST /api/books/{id}/reviews"). UserId lấy từ token.
/// Chưa mượn–trả sách này → 409 (BR-10, <c>REVIEW_NOT_ALLOWED</c>). Nhận xét để trống → 400 (UC-09 [E2]).
/// </summary>
public sealed class CreateReviewRequest
{
    [Range(ValidationLimits.RatingMin, ValidationLimits.RatingMax)]
    public required int Rating { get; init; }

    [StringLength(ValidationLimits.ReviewCommentMaxLength, MinimumLength = 1)]
    public required string Comment { get; init; }
}
