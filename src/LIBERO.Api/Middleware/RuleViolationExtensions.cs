using LIBERO.Api.Domain;

namespace LIBERO.Api.Middleware;

public static class RuleViolationExtensions
{
    /// <summary>NotFound → 404 (BR-43), Forbidden → 403 (BR-42), Conflict → 409 (BR-44); giữ nguyên Code và thông báo tiếng Việt.</summary>
    public static ApiException ToApiException(this RuleViolation violation) => violation.Kind switch
    {
        ViolationKind.NotFound => new ApiException(StatusCodes.Status404NotFound, violation.Message, violation.Code),
        ViolationKind.Forbidden => new ApiException(StatusCodes.Status403Forbidden, violation.Message, violation.Code),
        ViolationKind.Conflict => new ApiException(StatusCodes.Status409Conflict, violation.Message, violation.Code),
        _ => throw new ArgumentOutOfRangeException(nameof(violation), violation.Kind, null)
    };

    /// <summary>Lấy giá trị hoặc ném <see cref="ApiException"/> để <c>ExceptionHandlingMiddleware</c> trả <c>ApiError</c>.</summary>
    public static T GetOrThrow<T>(this Result<T> result)
        => result.IsSuccess ? result.Value : throw result.Violation!.ToApiException();
}
