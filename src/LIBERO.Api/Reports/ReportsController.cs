using LIBERO.Api.Security;
using LIBERO.Contracts.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Reports;

/// <summary>Báo cáo tóm tắt theo kỳ cho Thủ thư và Quản trị viên (CONTRACT_MAPPING #40, BE-307).</summary>
[ApiController]
[Route("api/reports")]
[Authorize(Policy = Policies.LibrarianOrAdmin)]
public sealed class ReportsController(IReportSummaryService reports) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<ReportSummaryDto>> GetSummaryAsync([FromQuery] ReportSummaryQuery request, CancellationToken ct)
        => Ok(await reports.GetSummaryAsync(request, ct));
}

