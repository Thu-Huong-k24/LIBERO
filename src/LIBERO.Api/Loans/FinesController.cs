using LIBERO.Api.Security;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Loans;

[ApiController]
[Route("api/fines")]
[Authorize]
public sealed class FinesController(
    LoanQueries queries,
    LoanService service,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>
    /// Danh sách khoản phạt của chính độc giả đang đăng nhập (CONTRACT_MAPPING #38, FR-LOAN-03, BR-16).
    /// </summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<PagedResult<FineDto>>> GetMine([FromQuery] PagedQuery request, CancellationToken ct)
        => Ok(await queries.GetMyFinesAsync(currentUser.UserId, request, ct));

    /// <summary>
    /// Tra cứu khoản phạt theo mã thẻ độc giả và trạng thái để thủ thư thu tiền mặt (CONTRACT_MAPPING #54, BE-306, FR-DESK-07, D-01).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<PagedResult<FineDto>>> Search([FromQuery] FineSearchQuery request, CancellationToken ct)
        => Ok(await queries.GetFinesAsync(request, ct));

    /// <summary>
    /// Thu tiền mặt một khoản phạt chưa thanh toán (CONTRACT_MAPPING #55, BE-306, FR-DESK-07, BR-16, BR-36, D-01).
    /// </summary>
    [HttpPut("{id:int}/collect")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<FineDto>> Collect(int id, CancellationToken ct)
    {
        if (id <= 0)
            throw Violations.FineNotFound().ToApiException();

        var fine = (await service.CollectFineAsync(id, currentUser.UserId, ct)).GetOrThrow();
        var dto = (await queries.GetFinesByIdsAsync([fine.FineId], ct)).SingleOrDefault()
            ?? throw new InvalidOperationException($"Không đọc lại được khoản phạt {fine.FineId}.");

        return Ok(dto);
    }
}
