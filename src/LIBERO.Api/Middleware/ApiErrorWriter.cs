using LIBERO.Contracts.Common;

namespace LIBERO.Api.Middleware;

/// <summary>Ghi <see cref="ApiError"/> ra response với cùng quy ước JSON của phần còn lại của API.</summary>
public static class ApiErrorWriter
{
    public static Task WriteAsync(HttpContext context, ApiError error)
    {
        context.Response.StatusCode = error.Status;
        return context.Response.WriteAsJsonAsync(error, context.RequestAborted);
    }

    /// <summary>Phản hồi lỗi không có thân (401/403/404/405…) do framework tạo ra.</summary>
    public static Task WriteForStatusAsync(HttpContext context)
    {
        var status = context.Response.StatusCode;
        return WriteAsync(context, new ApiError { Status = status, Message = ApiMessages.ForStatus(status) });
    }

    public static ApiError From(ApiException ex) => new()
    {
        Status = ex.StatusCode,
        Message = ex.Message,
        Code = ex.Code,
        FieldErrors = ex.FieldErrors
    };
}
