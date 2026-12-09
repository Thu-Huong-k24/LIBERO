using LIBERO.Api.Auth;
using LIBERO.Contracts.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Admin;

/// <summary>Cấu hình hệ thống của Admin (CONTRACT_MAPPING #42, UC-15, FR-CFG-01). BE-106: chỉ đọc; ghi và gửi thử là BE-107.</summary>
[ApiController]
[Route("api/admin/config")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminConfigController(ISystemConfigService config) : ControllerBase
{
    /// <summary>CONTRACT_MAPPING #42. Không trả App Password, chỉ <c>IsAppPasswordSet</c> (NFR-05).</summary>
    [HttpGet]
    public async Task<ActionResult<SystemConfigDto>> Get(CancellationToken ct) => Ok(await config.GetAsync(ct));
}
