using System.Text.Json;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Users;
using LIBERO.Services.Auth;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.Services.Api;

/// <summary>
/// FE-101: đăng nhập qua <c>POST /api/auth/login</c> rồi <c>GET /api/me</c> lấy họ tên và email thật (CONTRACT_MAPPING #1, #6).
/// Các thao tác còn lại của <see cref="IAuthService"/>
/// (khôi phục mật khẩu) chưa có endpoint nên trả thất bại rõ ràng thay vì giả thành công: tắt cờ <c>Api:UseAuth</c> để dùng mock.
/// <para>
/// Thành công thì ghi token vào <see cref="ITokenStore"/> <b>trước</b> khi trả kết quả (giao diện bắt đầu phiên sau đó, xem
/// <see cref="SessionTokenBinding"/>). Mã người dùng lấy từ claim <c>sub</c> của JWT (chỉ đọc, client không kiểm chữ ký: server mới là
/// hàng rào bảo mật); vai trò lấy từ <see cref="LoginResponse.Role"/>.
/// </para>
/// <para>
/// <see cref="LoginResponse"/> không có họ tên và email nên sau khi ghi token adapter gọi <c>GET /me</c>; hồ sơ không lấy được (hoặc không khớp
/// token) thì đăng nhập <b>thất bại</b> và token bị xóa, thay vì vào ứng dụng với tên hiển thị sai.
/// </para>
/// </summary>
public sealed class ApiAuthService(ApiClient api, ITokenStore tokens) : IAuthService
{
    public const string NotConnectedMessage = "Chức năng này chưa kết nối API. Tắt cờ Api:UseAuth để dùng bản mock.";
    public const string InvalidResponseMessage = "Máy chủ trả về thông tin đăng nhập không hợp lệ. Vui lòng thử lại.";

    public async Task<AuthResult> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        var identifier = userName?.Trim() ?? string.Empty;

        // Yêu cầu đăng nhập không được mang token cũ (nếu còn sót lại từ phiên trước).
        tokens.Clear();

        var result = await api.PostAsync<LoginResponse>(
            "api/auth/login",
            new LoginRequest { Identifier = identifier, Password = password },
            cancellationToken);

        if (!result.IsSuccess)
            return AuthResult.Fail(FailureMessage(result.Failure!));

        var response = result.Value!;
        if (string.IsNullOrWhiteSpace(response.AccessToken)
            || !TryReadSubject(response.AccessToken, out var userId)
            || !TryMapRole(response.Role, out var role))
        {
            return AuthResult.Fail(InvalidResponseMessage);
        }

        // Ghi token trước: GET /me cần Bearer, và giao diện chỉ bắt đầu phiên sau khi adapter trả kết quả.
        tokens.Set(response.AccessToken);

        var profile = await api.GetAsync<UserDto>("api/me", cancellationToken);
        if (!profile.IsSuccess)
        {
            tokens.Clear();
            return AuthResult.Fail(FailureMessage(profile.Failure!));
        }

        var me = profile.Value!;
        if (me.UserId != userId || me.Role != response.Role || string.IsNullOrWhiteSpace(me.FullName))
        {
            tokens.Clear();
            return AuthResult.Fail(InvalidResponseMessage);
        }

        return AuthResult.Ok(new AuthenticatedUser(ApiIds.ToUi(me.UserId), me.FullName, me.Email, role));
    }

    /// <summary>
    /// UC-02, <c>POST /api/auth/register</c> (CONTRACT_MAPPING #2). Đăng ký không đăng nhập và không giữ token: thành công trả <see cref="AuthResult.Ok()"/>
    /// như mock, người dùng đăng nhập sau đó. Vai trò và mã người dùng do server quyết định, request không mang hai trường này.
    /// Lỗi 409 (<c>DUPLICATE_EMAIL</c>, <c>DUPLICATE_IDENTITY_NUMBER</c>) và 400 hiện thông báo tiếng Việt của server.
    /// </summary>
    public async Task<AuthResult> RegisterAsync(RegistrationRequest request, CancellationToken cancellationToken = default)
    {
        var body = new RegisterRequest
        {
            FullName = (request.FullName ?? string.Empty).Trim(),
            Email = (request.Email ?? string.Empty).Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Replace(" ", string.Empty),
            IdentityNumber = (request.IdNumber ?? string.Empty).Trim(),
            Password = request.Password ?? string.Empty // gửi nguyên văn, không cắt khoảng trắng
        };

        var result = await api.PostAsync<UserDto>("api/auth/register", body, cancellationToken);
        return result.IsSuccess ? AuthResult.Registered(result.Value?.UserCode) : AuthResult.Fail(FailureMessage(result.Failure!));
    }

    public Task<AuthResult> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(AuthResult.Fail(NotConnectedMessage));

    public Task<AuthResult> VerifyOtpAsync(string email, string otp, CancellationToken cancellationToken = default)
        => Task.FromResult(AuthResult.Fail(NotConnectedMessage));

    public Task<AuthResult> ResetPasswordAsync(string email, string newPassword, CancellationToken cancellationToken = default)
        => Task.FromResult(AuthResult.Fail(NotConnectedMessage));

    // Thông báo của server (tiếng Việt, theo BR). Lỗi 400: ưu tiên thông báo của trường đầu tiên để người dùng biết cần sửa gì.
    private static string FailureMessage(ApiFailure failure)
    {
        if (failure.Kind == ApiFailureKind.Validation
            && failure.FieldErrors?.Values.SelectMany(v => v).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) is { } field)
        {
            return field;
        }

        return failure.Message;
    }

    private static bool TryMapRole(ContractRole role, out UiRole mapped)
    {
        switch (role)
        {
            case ContractRole.Reader: mapped = UiRole.Reader; return true;
            case ContractRole.Librarian: mapped = UiRole.Librarian; return true;
            case ContractRole.Admin: mapped = UiRole.Admin; return true;
            default: mapped = default; return false;
        }
    }

    /// <summary>Đọc claim <c>sub</c> (UserId dương) từ payload JWT, không kiểm chữ ký.</summary>
    internal static bool TryReadSubject(string jwt, out int userId)
    {
        userId = 0;
        var parts = jwt.Split('.');
        if (parts.Length != 3)
            return false;

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var doc = JsonDocument.Parse(Convert.FromBase64String(payload));
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("sub", out var sub))
                return false;

            var text = sub.ValueKind == JsonValueKind.String ? sub.GetString() : sub.GetRawText();
            return ApiIds.TryToApi(text, out userId);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return false;
        }
    }
}
