using LIBERO.Api.Auditing;
using LIBERO.Api.Security;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Admin;

/// <summary>Nhật ký thao tác cho Admin (CONTRACT_MAPPING #45, UC-15 tab "Audit log", FR-CFG-03, BR-36). BE-108: chỉ đọc.</summary>
[ApiController]
[Route("api/admin/audit-logs")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AuditLogsController(IAuditLogQueries auditLogs) : ControllerBase
{
    /// <summary>CONTRACT_MAPPING #45, D-16: phân trang, mới nhất trước, không bộ lọc. Không có endpoint sửa/xóa (BR-36).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> Get([FromQuery] PagedQuery request, CancellationToken ct)
        => Ok(await auditLogs.GetAsync(request, ct));
}
