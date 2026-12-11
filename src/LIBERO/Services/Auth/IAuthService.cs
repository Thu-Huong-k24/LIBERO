using LIBERO.Models;

namespace LIBERO.Services.Auth;

/// <summary>Người dùng đã được xác thực: mã, họ tên, email và vai trò do DỮ LIỆU tài khoản quyết định (không do người dùng chọn).</summary>
public sealed record AuthenticatedUser(string Id, string FullName, string Email, UserRole Role);

/// <param name="UserCode">Đăng ký thành công: mã người dùng / mã thẻ máy chủ vừa cấp (BR-26); null nếu dịch vụ không biết (mock).</param>
public sealed record AuthResult(bool Success, string? ErrorMessage = null, AuthenticatedUser? User = null, string? UserCode = null)
{
    public static AuthResult Ok() => new(true);

    /// <summary>Đăng ký thành công, kèm mã người dùng máy chủ vừa cấp để báo cho người dùng.</summary>
    public static AuthResult Registered(string? userCode) => new(true, UserCode: string.IsNullOrWhiteSpace(userCode) ? null : userCode);

    /// <summary>Đăng nhập thành công, kèm người dùng đã xác thực (vai trò lấy từ tài khoản).</summary>
    public static AuthResult Ok(AuthenticatedUser user) => new(true, null, user);

    public static AuthResult Fail(string message) => new(false, message);
}

public sealed record RegistrationRequest(string FullName, string Email, string Phone, string IdNumber, string Password);

/// <summary>
/// Hợp đồng xác thực phía giao diện. Hiện chỉ có bản mock (MockAuthService); khi backend sẵn sàng sẽ
/// thêm bản gọi API mà không phải sửa ViewModel/View.
/// </summary>
public interface IAuthService
{
    /// <summary>Xác thực bằng tên đăng nhập/email và mật khẩu. Thành công thì <see cref="AuthResult.User"/> chứa vai trò của tài khoản.</summary>
    Task<AuthResult> SignInAsync(string userName, string password, CancellationToken cancellationToken = default);

    Task<AuthResult> RegisterAsync(RegistrationRequest request, CancellationToken cancellationToken = default);

    Task<AuthResult> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default);

    Task<AuthResult> VerifyOtpAsync(string email, string otp, CancellationToken cancellationToken = default);

    Task<AuthResult> ResetPasswordAsync(string email, string newPassword, CancellationToken cancellationToken = default);
}
