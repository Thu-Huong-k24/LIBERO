using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Contracts.Common;

namespace LIBERO.Services.Api;

/// <summary>
/// Gọi API LIBERO bằng DTO của <c>LIBERO.Contracts</c>. Không ném ngoại lệ cho lỗi HTTP/mạng: trả <see cref="ApiResult{T}"/>
/// mang <see cref="ApiFailure"/> đã ánh xạ từ <see cref="ApiError"/>, và báo <see cref="IApiFailureHandler"/> một lần cho mỗi lỗi.
/// Chỉ ném <see cref="OperationCanceledException"/> khi chính người gọi hủy. Đường dẫn là tương đối so với
/// <c>BaseAddress</c> (ví dụ <c>"api/auth/login"</c>); nhờ không dùng <c>ConfigureAwait(false)</c>, phần tiếp theo chạy lại
/// trên luồng giao diện nên handler được phép đụng tới phiên và toast.
/// </summary>
public sealed class ApiClient(HttpClient http, IApiFailureHandler? failureHandler = null)
{
    // Khớp quy ước JSON của API (CONTRACT_MAPPING §3): camelCase; enum là chuỗi do [JsonConverter] trên từng enum của Contracts.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Uri? BaseAddress => http.BaseAddress;

    public Task<ApiResult<T>> GetAsync<T>(string path, CancellationToken ct = default)
        => SendAsync<T>(HttpMethod.Get, path, null, ct);

    public Task<ApiResult<T>> PostAsync<T>(string path, object? body, CancellationToken ct = default)
        => SendAsync<T>(HttpMethod.Post, path, body, ct);

    public Task<ApiResult<T>> PostMultipartAsync<T>(string path, Func<HttpContent> buildContent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(buildContent);
        return SendContentAsync<T>(HttpMethod.Post, path, buildContent, ct);
    }

    public Task<ApiResult<T>> PutAsync<T>(string path, object? body, CancellationToken ct = default)
        => SendAsync<T>(HttpMethod.Put, path, body, ct);

    public Task<ApiResult<T>> DeleteAsync<T>(string path, CancellationToken ct = default)
        => SendAsync<T>(HttpMethod.Delete, path, null, ct);

    public Task<ApiResult> PostAsync(string path, object? body, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, path, body, ct);

    public Task<ApiResult> PutAsync(string path, object? body, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Put, path, body, ct);

    public Task<ApiResult> DeleteAsync(string path, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Delete, path, null, ct);

    private Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
        => SendContentAsync<T>(
            method,
            path,
            body is not null ? () => JsonContent.Create(body, body.GetType(), options: Json) : null,
            ct);

    private async Task<ApiResult<T>> SendContentAsync<T>(
        HttpMethod method, string path, Func<HttpContent>? buildContent, CancellationToken ct)
    {
        var (value, failure) = await ExecuteAsync<T>(method, path, buildContent, readBody: true, ct);
        return failure is null ? ApiResult<T>.Ok(value!) : ApiResult<T>.Fail(failure);
    }

    private async Task<ApiResult> SendNoContentAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        Func<HttpContent>? buildContent = body is not null
            ? () => JsonContent.Create(body, body.GetType(), options: Json)
            : null;
        var (_, failure) = await ExecuteAsync<object>(method, path, buildContent, readBody: false, ct);
        return failure is null ? ApiResult.Ok() : ApiResult.Fail(failure);
    }

    private async Task<(T? Value, ApiFailure? Failure)> ExecuteAsync<T>(
        HttpMethod method, string path, Func<HttpContent>? buildContent, bool readBody, CancellationToken ct)
    {
        ApiFailure failure;
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (buildContent is not null)
                request.Content = buildContent();

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                if (!readBody)
                    return (default, null);

                var value = await ReadValueAsync<T>(response, ct);
                if (value is not null)
                    return (value, null);

                failure = new ApiFailure(ApiFailureKind.Unexpected, (int)response.StatusCode, ApiFailure.UnexpectedMessage);
            }
            else
            {
                failure = await ReadFailureAsync(response, ct);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or System.IO.IOException)
        {
            // IOException: luồng thân phản hồi bị ngắt giữa chừng (không phải lúc nào cũng được bọc thành HttpRequestException).
            failure = new ApiFailure(ApiFailureKind.Network, 0, ApiFailure.NetworkMessage);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // HttpClient.Timeout: không phải người dùng hủy.
            failure = new ApiFailure(ApiFailureKind.Network, 0, ApiFailure.TimeoutMessage);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // NotSupportedException: Content-Type/kiểu dữ liệu không đọc được thành JSON.
            failure = new ApiFailure(ApiFailureKind.Unexpected, 0, ApiFailure.UnexpectedMessage);
        }

        failureHandler?.Handle(failure);
        return (default, failure);
    }

    private static async Task<T?> ReadValueAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            return default;
        return await response.Content.ReadFromJsonAsync<T>(Json, ct);
    }

    private static async Task<ApiFailure> ReadFailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var status = (int)response.StatusCode;
        var error = await TryReadErrorAsync(response, ct);

        var (kind, fallbackMessage) = status switch
        {
            401 => (ApiFailureKind.Unauthorized, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại."),
            403 when error?.Code == ApiErrorCodes.AccountLocked => (ApiFailureKind.AccountLocked, "Tài khoản của bạn đã bị khóa."),
            403 => (ApiFailureKind.Forbidden, "Bạn không có quyền thực hiện thao tác này."),
            400 => (ApiFailureKind.Validation, "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại các trường nhập liệu."),
            404 => (ApiFailureKind.NotFound, "Không tìm thấy tài nguyên được yêu cầu."),
            409 => (ApiFailureKind.Conflict, "Thao tác xung đột với trạng thái hiện tại của dữ liệu."),
            >= 500 => (ApiFailureKind.Server, ApiFailure.ServerMessage),
            _ => (ApiFailureKind.Unexpected, ApiFailure.UnexpectedMessage)
        };

        // Lỗi 5xx: không hiển thị nội dung máy chủ gửi (có thể là trang lỗi của proxy), chỉ dùng thông báo chung.
        // Ngoại lệ: 502 SMTP_TEST_FAILED là ApiError do API soạn (UC-15 [E2]: hiển thị lỗi kết nối SMTP), không chứa bí mật.
        var showServerMessage = kind != ApiFailureKind.Server || error?.Code == ApiErrorCodes.SmtpTestFailed;
        var message = !showServerMessage || string.IsNullOrWhiteSpace(error?.Message)
            ? fallbackMessage
            : error!.Message;
        return new ApiFailure(kind, status, message, error?.Code, error?.FieldErrors);
    }

    private static async Task<ApiError?> TryReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ApiError>(Json, ct);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return null; // thân rỗng, HTML, hoặc không đúng hình dạng ApiError
        }
    }
}

public static class ApiClientFactory
{
    /// <summary>Dựng <see cref="ApiClient"/> theo cấu hình: BaseAddress, thời gian chờ, gắn Bearer từ <paramref name="tokens"/>.</summary>
    /// <param name="innerHandler">Chỉ để test (giả máy chủ); mặc định <see cref="HttpClientHandler"/>.</param>
    public static ApiClient Create(
        Config.ApiOptions options, ITokenStore tokens, IApiFailureHandler? failureHandler = null,
        HttpMessageHandler? innerHandler = null)
    {
        var bearer = new BearerTokenHandler(tokens, options.BaseUri, innerHandler ?? new HttpClientHandler());
        var http = new HttpClient(bearer)
        {
            BaseAddress = options.BaseUri,
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
        };
        return new ApiClient(http, failureHandler);
    }
}
