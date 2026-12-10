using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LIBERO.Api.Security;

namespace LIBERO.Api.Accounts;

/// <summary>Hồ sơ cá nhân và đổi mật khẩu của người đang đăng nhập (CONTRACT_MAPPING #6–#8, UC-18). Mọi vai trò dùng được.</summary>
[ApiController]
[Route("api/me")]
[Authorize(Policy = Policies.AnyRole)]
public sealed class MeController(IProfileService profile) : ControllerBase
{
    /// <summary>CONTRACT_MAPPING #6, FR-ACC-01. Chỉ trả hồ sơ của người trong token.</summary>
    [HttpGet]
    public async Task<ActionResult<UserDto>> Get(CancellationToken ct)
        => Ok(await profile.GetAsync(ct));

    /// <summary>CONTRACT_MAPPING #7, FR-ACC-01, BR-26, D-09.</summary>
    [HttpPut]
    public async Task<ActionResult<UserDto>> Update([FromBody] UpdateProfileRequest request, CancellationToken ct)
        => Ok(await profile.UpdateAsync(request, ct));

    /// <summary>CONTRACT_MAPPING #8, FR-ACC-02, BR-27, D-09: 200 thân rỗng.</summary>
    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        await profile.ChangePasswordAsync(request, ct);
        return Ok();
    }
}
