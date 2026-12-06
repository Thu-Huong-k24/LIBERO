using LIBERO.Api.Middleware;
using LIBERO.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LIBERO.Api.Auth;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(ILoginService login) : ControllerBase
{
    /// <summary>Đăng nhập (CONTRACT_MAPPING #1, UC-01, FR-AUTH-01/02/03, BR-28, BR-29). Công khai, giới hạn tần suất theo IP.</summary>
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.PublicAuth)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(await login.LoginAsync(request, ct));
}
