using LIBERO.Api.Security;
using LIBERO.Contracts.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Reports;

/// <summary>Dashboard theo vai trò trong JWT (CONTRACT_MAPPING #39, BE-307).</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = Policies.AnyRole)]
public sealed class DashboardController(IDashboardService dashboard, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> GetAsync(CancellationToken ct)
        => Ok(await dashboard.GetAsync(currentUser.UserId, currentUser.Role, ct));
}

