using LIBERO.Contracts.Common;

namespace LIBERO.Api.Middleware;

/// <summary>
/// Lỗi nghiệp vụ/HTTP có kiểm soát. Service ném ngoại lệ này, <see cref="ExceptionHandlingMiddleware"/> đổi thành
/// <see cref="ApiError"/> đúng mã HTTP (BR-41…BR-45, D-02). <see cref="Exception.Message"/> là thông báo tiếng Việt
/// hiển thị cho người dùng, nên không được đưa chi tiết kỹ thuật vào đây.
/// </summary>
public sealed class ApiException : Exception
{
    public int StatusCode { get; }

    /// <summary>Một hằng trong <see cref="ApiErrorCodes"/> (không dùng chuỗi tự do).</summary>
    public string? Code { get; }

    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; }

    public ApiException(int statusCode, string message, string? code = null,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        : base(message)
    {
        if (statusCode is < 400 or > 599)
            throw new ArgumentOutOfRangeException(nameof(statusCode), "ApiException chỉ dùng cho mã lỗi 4xx/5xx.");
        StatusCode = statusCode;
        Code = code;
        FieldErrors = fieldErrors;
    }

    /// <summary>400 (BR-45) kèm lỗi theo từng trường; khóa là tên trường PascalCase như DTO.</summary>
    public static ApiException Validation(IReadOnlyDictionary<string, string[]> fieldErrors,
        string message = ApiMessages.ValidationFailed)
        => new(StatusCodes.Status400BadRequest, message, ApiErrorCodes.ValidationFailed, fieldErrors);

    public static ApiException Unauthorized(string message = ApiMessages.Unauthorized, string? code = null)
        => new(StatusCodes.Status401Unauthorized, message, code);

    public static ApiException Forbidden(string message = ApiMessages.Forbidden, string? code = null)
        => new(StatusCodes.Status403Forbidden, message, code);

    /// <summary>404 (BR-43): sách, đơn đặt giữ, phiếu mượn, người dùng không tồn tại.</summary>
    public static ApiException NotFound(string message = ApiMessages.NotFound)
        => new(StatusCodes.Status404NotFound, message);

    /// <summary>409 (BR-44): đầu vào đúng định dạng nhưng vi phạm luật nghiệp vụ; <paramref name="code"/> để FE phân nhánh.</summary>
    public static ApiException Conflict(string code, string message)
        => new(StatusCodes.Status409Conflict, message, code);

    /// <summary>502, ví dụ <see cref="ApiErrorCodes.SmtpTestFailed"/> (UC-15 [E2]).</summary>
    public static ApiException BadGateway(string code, string message)
        => new(StatusCodes.Status502BadGateway, message, code);
}
