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
public sealed class AuthController(ILoginService login, IRegisterService register) : ControllerBase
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
}
