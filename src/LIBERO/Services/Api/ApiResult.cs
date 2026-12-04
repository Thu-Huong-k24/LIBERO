using LIBERO.Models;

namespace LIBERO.Services.Api;

/// <summary>Kết quả gọi API không có thân phản hồi (PUT/DELETE trả 204…). Thành công khi <see cref="Failure"/> là null.</summary>
public sealed record ApiResult(ApiFailure? Failure)
{
    public bool IsSuccess => Failure is null;

    public static ApiResult Ok() => new((ApiFailure?)null);

    public static ApiResult Fail(ApiFailure failure) => new(failure);

    /// <summary>Đổi sang kết quả cho giao diện hiện có; lỗi mang theo <c>ErrorCode</c> và <c>FieldErrors</c>.</summary>
    public ServiceResult ToServiceResult(string? successMessage = null)
        => Failure is null ? ServiceResult.Ok(successMessage) : Failure.ToServiceResult();
}

/// <summary>Kết quả gọi API có giá trị. Adapter <c>ApiXxxService</c> đổi DTO sang model UI rồi trả <see cref="ServiceResult{T}"/>.</summary>
public sealed record ApiResult<T>(T? Value, ApiFailure? Failure)
{
    public bool IsSuccess => Failure is null;

    public static ApiResult<T> Ok(T value) => new(value, null);

    public static ApiResult<T> Fail(ApiFailure failure) => new(default, failure);

    /// <summary>Dùng khi không cần đổi kiểu (DTO đã là thứ UI cần); thường adapter tự ánh xạ <see cref="Value"/>.</summary>
    public ServiceResult<T> ToServiceResult()
        => Failure is null ? ServiceResult<T>.Ok(Value!) : Failure.ToServiceResult<T>();
}

public static class ApiFailureExtensions
{
    public static ServiceResult ToServiceResult(this ApiFailure failure)
        => new(false, failure.Message) { ErrorCode = failure.Code, FieldErrors = failure.FieldErrors };

    public static ServiceResult<T> ToServiceResult<T>(this ApiFailure failure)
        => new(false, default, failure.Message) { ErrorCode = failure.Code, FieldErrors = failure.FieldErrors };
}
