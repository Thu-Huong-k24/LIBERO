using LIBERO.Api.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Loans;

[ApiController]
[Route("api/fines")]
[Authorize]
public sealed class FinesController(LoanQueries queries, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>
    /// Danh sách khoản phạt của chính độc giả đang đăng nhập (CONTRACT_MAPPING #38, FR-LOAN-03, BR-16).
    /// </summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<PagedResult<FineDto>>> GetMine([FromQuery] PagedQuery request, CancellationToken ct)
        => Ok(await queries.GetMyFinesAsync(currentUser.UserId, request, ct));
}
