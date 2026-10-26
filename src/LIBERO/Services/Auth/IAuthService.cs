using LIBERO.Models;

namespace LIBERO.Services.Auth;

public sealed record AuthResult(bool Success, string? ErrorMessage = null)
{
    public static AuthResult Ok() => new(true);

    public static AuthResult Fail(string message) => new(false, message);
}

public sealed record RegistrationRequest(string FullName, string Email, string Phone, string IdNumber, string Password);

/// <summary>
/// Hợp đồng xác thực phía giao diện. Hiện chỉ có bản mock (MockAuthService); khi backend sẵn sàng sẽ
/// thêm bản gọi API mà không phải sửa ViewModel/View.
/// </summary>
public interface IAuthService
{
    /// <param name="demoRole">Vai trò do ô "Vai trò (demo)" chọn; bản thật sẽ lấy từ phản hồi của máy chủ.</param>
    Task<AuthResult> SignInAsync(string userName, string password, UserRole demoRole, CancellationToken cancellationToken = default);

    Task<AuthResult> RegisterAsync(RegistrationRequest request, CancellationToken cancellationToken = default);

    Task<AuthResult> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default);

    Task<AuthResult> VerifyOtpAsync(string email, string otp, CancellationToken cancellationToken = default);

    Task<AuthResult> ResetPasswordAsync(string email, string newPassword, CancellationToken cancellationToken = default);
}
