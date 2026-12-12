using LIBERO.Api.Middleware;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LIBERO.Api.Accounts;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(
    ILoginService login,
    IRegisterService register,
    IForgotPasswordService forgotPassword) : ControllerBase
{
    /// <summary>Đăng nhập (CONTRACT_MAPPING #1, UC-01, FR-AUTH-01/02/03, BR-28, BR-29). Công khai, giới hạn tần suất theo IP.</summary>
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.PublicAuth)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(await login.LoginAsync(request, ct));

    /// <summary>
    /// Độc giả tự đăng ký (CONTRACT_MAPPING #2, UC-02, FR-AUTH-06, BR-26, BR-27). Công khai, giới hạn tần suất theo IP.
    /// Vai trò luôn là Reader, mã người dùng do server sinh: request không nhận hai trường này.
    /// </summary>
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicies.PublicAuth)]
    public async Task<ActionResult<UserDto>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var created = await register.RegisterAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>
    /// Khởi tạo khôi phục mật khẩu (CONTRACT_MAPPING #3, UC-03, FR-AUTH-07, BR-31): sinh OTP 6 chữ số, băm,
    /// hạn 5 phút và xếp email OTP qua outbox. Công khai, giới hạn tần suất theo IP.
    /// </summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimitPolicies.PublicAuth)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        await forgotPassword.RequestAsync(request, ct);
        return Ok();
    }

    /// <summary>
    /// Xác thực mã OTP khôi phục mật khẩu (CONTRACT_MAPPING #4, UC-03, FR-AUTH-07, BR-31, D-11):
    /// kiểm OTP chưa hết hạn, còn lượt thử (&lt; 5 lần sai), không tiêu thụ OTP. Công khai, giới hạn tần suất theo IP.
    /// </summary>
    [HttpPost("verify-otp")]
    [EnableRateLimiting(RateLimitPolicies.PublicAuth)]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken ct)
    {
        await forgotPassword.VerifyOtpAsync(request, ct);
        return Ok();
    }

    /// <summary>
    /// Đặt lại mật khẩu mới bằng OTP hợp lệ (CONTRACT_MAPPING #5, UC-03, FR-AUTH-07, BR-31, BR-36, D-11):
    /// kiểm lại OTP, tiêu thụ OTP một lần, cập nhật mật khẩu và ghi Audit Log. Công khai, giới hạn tần suất theo IP.
    /// </summary>
    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitPolicies.PublicAuth)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        await forgotPassword.ResetPasswordAsync(request, ct);
        return Ok();
    }
}
