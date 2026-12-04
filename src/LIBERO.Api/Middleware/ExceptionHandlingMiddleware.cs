using LIBERO.Contracts.Common;

namespace LIBERO.Api.Middleware;

/// <summary>
/// Đổi mọi ngoại lệ thành <see cref="ApiError"/> (BR-41…BR-45). Ngoại lệ không lường trước trả 500 với thông báo
/// chung; chi tiết (stack trace, nội dung ngoại lệ) chỉ ghi log, không bao giờ trả cho client.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Client đã ngắt kết nối: không còn ai để ghi phản hồi.
            logger.LogDebug("Request bị hủy bởi client: {Method} {Path}", context.Request.Method, context.Request.Path);
        }
        catch (Exception ex) when (context.Response.HasStarted)
        {
            // Đã gửi header, không thể đổi mã trạng thái: ghi log rồi để server cắt kết nối.
            logger.LogError(ex, "Lỗi sau khi response đã bắt đầu: {Method} {Path}", context.Request.Method, context.Request.Path);
            throw;
        }
        catch (ApiException ex)
        {
            logger.LogInformation("ApiException {Status} {Code}: {Message}", ex.StatusCode, ex.Code, ex.Message);
            ResetResponse(context);
            await ApiErrorWriter.WriteAsync(context, ApiErrorWriter.From(ex));
        }
        catch (BadHttpRequestException ex)
        {
            // Request sai ở tầng HTTP (thân quá lớn, header lỗi…): giữ mã 4xx của Kestrel.
            logger.LogInformation(ex, "BadHttpRequest {Status}: {Method} {Path}", ex.StatusCode, context.Request.Method, context.Request.Path);
            ResetResponse(context);
            var status = ex.StatusCode is >= 400 and < 500 ? ex.StatusCode : StatusCodes.Status400BadRequest;
            await ApiErrorWriter.WriteAsync(context, new ApiError
            {
                Status = status,
                Message = ApiMessages.ForStatus(status),
                Code = status == StatusCodes.Status400BadRequest ? ApiErrorCodes.ValidationFailed : null
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi không xử lý được: {Method} {Path}", context.Request.Method, context.Request.Path);
            ResetResponse(context);
            await ApiErrorWriter.WriteAsync(context, new ApiError
            {
                Status = StatusCodes.Status500InternalServerError,
                Message = ApiMessages.InternalError
            });
        }
    }

    /// <summary>Header mô tả thân/cách lưu của phản hồi thành công dự định; phản hồi lỗi JSON không được thừa hưởng chúng.</summary>
    private static readonly string[] BodyAndCacheHeaders =
    [
        "Content-Encoding", "Content-Disposition", "ETag", "Last-Modified",
        "Cache-Control", "Expires", "Pragma", "Set-Cookie"
    ];

    /// <summary>
    /// Chỉ bỏ những gì mô tả thân phản hồi cũ hoặc cách lưu nó (<see cref="BodyAndCacheHeaders"/>). Không gọi
    /// <c>Response.Clear()</c> vì nó xóa luôn mọi header đã đặt (CORS, v.v.) khiến client không đọc được phản hồi lỗi.
    /// </summary>
    private static void ResetResponse(HttpContext context)
    {
        var response = context.Response;
        response.ContentLength = null;
        response.ContentType = null;
        foreach (var header in BodyAndCacheHeaders)
            response.Headers.Remove(header);
    }
}
