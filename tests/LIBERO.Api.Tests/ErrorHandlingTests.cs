using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>BE-004: mọi lỗi 4xx/5xx trả <see cref="ApiError"/> đúng mã HTTP và Code (BR-41…BR-45, D-02).</summary>
public class ErrorHandlingTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly HttpClient _authenticated;

    public ErrorHandlingTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
        _authenticated = factory.CreateClient();
        _authenticated.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.For(UserRole.Admin));
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<ApiError> Error(HttpResponseMessage r)
        => (await r.Content.ReadFromJsonAsync<ApiError>(new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;

    private async Task<HttpResponseMessage> PostJson(string url, string json)
        => await _client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    // ---- 404 (BR-43) ----

    [Fact]
    public async Task BE_004_BR_43_NotFoundException_Returns404_WithVietnameseMessage()
    {
        var response = await _client.GetAsync("/_test/not-found");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(404, error.Status);
        Assert.Equal("Không tìm thấy sách.", error.Message);
        Assert.Null(error.Code);
    }

    [Fact]
    public async Task BE_004_BR_43_UnknownRoute_WithToken_Returns404_ApiError()
    {
        var response = await _authenticated.GetAsync("/khong-ton-tai");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(404, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public async Task BE_004_BR_43_ControllerNotFoundWithoutBody_Returns404_ApiError()
    {
        var response = await _client.GetAsync("/_test/empty-404");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(404, (await Error(response)).Status);
    }

    [Fact]
    public async Task BE_004_BR_41_UnknownRoute_WithoutToken_Returns401_NotRevealingRoutes()
    {
        // Fallback policy: mọi thứ không khai báo [AllowAnonymous] đều cần JWT, kể cả route không tồn tại.
        var response = await _client.GetAsync("/khong-ton-tai");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(401, (await Error(response)).Status);
    }

    // ---- 409 (BR-44) ----

    [Fact]
    public async Task BE_004_BR_44_ConflictException_Returns409_WithCode()
    {
        var response = await _client.GetAsync("/_test/conflict");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(409, error.Status);
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, error.Code);
        Assert.Equal("Độc giả đã vượt hạn mức mượn.", error.Message);
    }

    // ---- 403 / 502 qua ApiException ----

    [Fact]
    public async Task BE_004_D_27_ForbiddenException_WithAccountLockedCode_Returns403()
    {
        var response = await _client.GetAsync("/_test/locked");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(403, error.Status);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Fact]
    public async Task BE_004_D_15_BadGatewayException_Returns502_WithSmtpTestFailed()
    {
        var response = await _client.GetAsync("/_test/bad-gateway");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(502, error.Status);
        Assert.Equal(ApiErrorCodes.SmtpTestFailed, error.Code);
    }

    // ---- 400 (BR-45) ----

    [Fact]
    public async Task BE_004_BR_45_ValidationException_Returns400_WithFieldErrors()
    {
        var response = await _client.GetAsync("/_test/validation");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(400, error.Status);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Equal(["Email đã được dùng."], error.FieldErrors!["Email"]);
    }

    [Fact]
    public async Task BE_004_BR_45_ModelValidation_Returns400_FieldErrorsKeyedByPascalCaseDtoField()
    {
        // Email sai định dạng, Password quá ngắn, thiếu FullName và IdentityNumber (required).
        var response = await PostJson("/_test/register", """{"email":"khong-phai-email","password":"1"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(400, error.Status);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.Contains("FullName", error.FieldErrors!.Keys);
        Assert.Contains("IdentityNumber", error.FieldErrors.Keys);
        // Khóa luôn PascalCase như DTO, không bị camelCase hóa.
        Assert.All(error.FieldErrors.Keys, k => Assert.True(char.IsUpper(k[0]), $"Khóa '{k}' không phải PascalCase"));
    }

    [Fact]
    public async Task BE_004_BR_45_DataAnnotationsErrors_AreVietnamese()
    {
        // Đủ trường `required` để đi qua deserialize, rồi vi phạm DataAnnotations.
        var response = await PostJson("/_test/register",
            """{"fullName":"A","email":"khong-phai-email","identityNumber":"1","password":"1"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Contains("Email", error.FieldErrors!.Keys);
        Assert.Contains("Password", error.FieldErrors.Keys);
        Assert.Equal("Trường Email không phải địa chỉ email hợp lệ.", error.FieldErrors["Email"][0]);
        Assert.StartsWith("Trường Password phải có ít nhất", error.FieldErrors["Password"][0]);
        Assert.All(error.FieldErrors.Values.SelectMany(v => v),
            m => Assert.DoesNotContain("The ", m, StringComparison.Ordinal));
    }

    [Fact]
    public async Task BE_004_BR_45_MissingRequiredProperties_AreReportedPerField_InVietnamese()
    {
        var response = await PostJson("/_test/register", "{}");

        var error = await Error(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["Trường FullName là bắt buộc."], error.FieldErrors!["FullName"]);
        Assert.Contains("Email", error.FieldErrors.Keys);
        Assert.Contains("IdentityNumber", error.FieldErrors.Keys);
        Assert.Contains("Password", error.FieldErrors.Keys);
    }

    [Fact]
    public async Task BE_004_BR_45_MalformedJson_Returns400_ApiError_WithoutLeakingParserDetails()
    {
        var response = await PostJson("/_test/register", "{ day khong phai json");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Equal([ "Nội dung gửi lên không phải JSON hợp lệ." ], error.FieldErrors![ModelStateKeyBody]);
    }

    private const string ModelStateKeyBody = "Body";

    [Fact]
    public async Task BE_004_BR_45_EmptyBody_Returns400_ApiError()
    {
        var response = await PostJson("/_test/register", "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(400, error.Status);
        Assert.NotNull(error.FieldErrors);
        Assert.All(error.FieldErrors!.Values.SelectMany(v => v), m => Assert.DoesNotContain("The ", m, StringComparison.Ordinal));
    }

    [Fact]
    public async Task BE_004_BR_45_InvalidEnumString_Returns400_FieldErrorOnThatField()
    {
        var response = await PostJson("/_test/create-user",
            """{"fullName":"A","email":"a@b.vn","role":"SieuNhanTrang","temporaryPassword":"12345678"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains("Role", error.FieldErrors!.Keys);
        Assert.All(error.FieldErrors.Values.SelectMany(v => v), m => Assert.DoesNotContain("could not be converted", m));
    }

    [Fact]
    public async Task BE_004_DR_08_EnumStringPascalCase_IsAcceptedInRequest()
    {
        var response = await PostJson("/_test/create-user",
            """{"fullName":"A","email":"a@b.vn","role":"Librarian","temporaryPassword":"12345678"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Librarian", (await Json(response)).GetProperty("role").GetString());
    }

    [Fact]
    public async Task BE_004_BR_45_InvalidQueryValue_Returns400_VietnameseMessage()
    {
        var response = await _client.GetAsync("/_test/paged?page=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains("Page", error.FieldErrors!.Keys);
        Assert.All(error.FieldErrors.Values.SelectMany(v => v), m => Assert.DoesNotContain("The ", m, StringComparison.Ordinal));
    }

    [Fact]
    public async Task BE_004_BR_45_OutOfRangeQueryValue_Returns400_RangeMessage()
    {
        var response = await _client.GetAsync("/_test/paged?page=0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Error(response);
        Assert.StartsWith("Trường Page phải nằm trong khoảng", error.FieldErrors!["Page"][0]);
    }

    [Fact]
    public async Task BE_004_ValidRequest_StillSucceeds()
    {
        var response = await PostJson("/_test/register",
            """{"fullName":"A","email":"a@b.vn","identityNumber":"1","password":"12345678"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- 500: không lộ chi tiết nội bộ ----

    [Fact]
    public async Task BE_004_UnhandledException_Returns500_ApiError_WithoutLeakingDetails()
    {
        var response = await _client.GetAsync("/_test/boom");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SECRET-INTERNAL-DETAIL", raw);
        Assert.DoesNotContain("hunter2", raw);
        Assert.DoesNotContain("InvalidOperationException", raw);
        Assert.DoesNotContain("   at ", raw);
        var error = JsonSerializer.Deserialize<ApiError>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(500, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    // ---- 405 / 415 do framework ----

    [Fact]
    public async Task BE_004_MethodNotAllowed_Returns405_ApiError()
    {
        var response = await _authenticated.PostAsync("/_test/not-found", null);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(405, (await Error(response)).Status);
    }

    [Fact]
    public async Task BE_004_UnsupportedMediaType_Returns415_ApiError()
    {
        var response = await _client.PostAsync("/_test/register", new StringContent("x", Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(415, (await Error(response)).Status);
    }

    // ---- Quy ước chung của mọi lỗi ----

    [Fact]
    public async Task BE_004_ErrorResponse_DoesNotInheritDownloadOrCacheHeadersOfTheFailedResponse()
    {
        var response = await _client.GetAsync("/_test/headers-then-throw");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.StartsWith("application/json", response.Content.Headers.ContentType!.MediaType);
        // Thân lỗi JSON không được bị trình duyệt tải về như tệp hay bị cache theo header của phản hồi thành công dự định.
        Assert.False(response.Content.Headers.Contains("Content-Disposition"));
        Assert.False(response.Headers.Contains("Cache-Control"));
        Assert.False(response.Content.Headers.Contains("Expires"));
        Assert.False(response.Headers.Contains("Pragma"));
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal("keep-me", Assert.Single(response.Headers.GetValues("X-Correlation-Id"))); // vẫn giữ header khác (CORS, v.v.)
    }

    [Theory]
    [InlineData("/_test/not-found", 404)]
    [InlineData("/_test/conflict", 409)]
    [InlineData("/_test/validation", 400)]
    [InlineData("/_test/boom", 500)]
    public async Task BE_004_ErrorBody_IsJsonCamelCase_StatusMatchesHttp_AndNeverHasStackTrace(string url, int status)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.StartsWith("application/json", response.Content.Headers.ContentType!.MediaType);
        var body = await Json(response);
        Assert.Equal(status, body.GetProperty("status").GetInt32());
        Assert.True(body.TryGetProperty("message", out _));
        Assert.False(body.TryGetProperty("Status", out _));
    }

    [Fact]
    public async Task BE_004_Message_KeepsVietnameseDiacritics_NotEscaped()
    {
        var response = await _client.GetAsync("/_test/not-found");

        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("Không tìm thấy sách.", raw);
    }

    // ---- Quy ước JSON (DR-08) ----

    [Fact]
    public async Task BE_004_DR_08_Success_IsCamelCase_AndEnumIsPascalCaseString()
    {
        var response = await _client.GetAsync("/_test/enum");

        var body = await Json(response);
        Assert.Equal("Librarian", body.GetProperty("role").GetString());
        Assert.Equal("A", body.GetProperty("fullName").GetString());
        Assert.False(body.TryGetProperty("Role", out _));
    }

    [Fact]
    public void BE_004_DR_08_EveryContractsEnum_HasStringEnumConverter()
    {
        var enums = typeof(UserRole).Assembly.GetTypes().Where(t => t.IsEnum).ToList();

        Assert.NotEmpty(enums);
        var missing = enums
            .Where(e => !e.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonConverterAttribute), false)
                .Cast<System.Text.Json.Serialization.JsonConverterAttribute>()
                .Any(a => a.ConverterType == typeof(System.Text.Json.Serialization.JsonStringEnumConverter)))
            .Select(e => e.FullName)
            .ToList();
        Assert.True(missing.Count == 0, "Enum thiếu JsonStringEnumConverter: " + string.Join(", ", missing));
    }
}
