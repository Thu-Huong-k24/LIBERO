using LIBERO.Api.Security;
using LIBERO.Contracts.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Admin;

/// <summary>Cấu hình hệ thống của Admin (CONTRACT_MAPPING #42–#44, UC-15, FR-CFG-01/02). BE-106 đọc; BE-107 ghi và gửi thử.</summary>
[ApiController]
[Route("api/admin/config")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminConfigController(ISystemConfigService config, ISmtpTestService smtpTest) : ControllerBase
{
    /// <summary>CONTRACT_MAPPING #42. Không trả App Password, chỉ <c>IsAppPasswordSet</c> (NFR-05).</summary>
    [HttpGet]
    public async Task<ActionResult<SystemConfigDto>> Get(CancellationToken ct) => Ok(await config.GetAsync(ct));

    /// <summary>CONTRACT_MAPPING #43, BR-35, BR-36. Ít nhất một nhóm; nhóm null = không đổi.</summary>
    [HttpPut]
    public async Task<ActionResult<SystemConfigDto>> Update([FromBody] UpdateSystemConfigRequest request, CancellationToken ct)
        => Ok(await config.UpdateAsync(request, ct));

    /// <summary>CONTRACT_MAPPING #44, D-15: không body; 200 trống hoặc 502 <c>SMTP_TEST_FAILED</c>.</summary>
    [HttpPost("smtp-test")]
    public async Task<IActionResult> SmtpTest(CancellationToken ct)
    {
        await smtpTest.SendTestEmailAsync(ct);
        return Ok();
    }
}
