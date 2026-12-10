using LIBERO.Api.Security;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Reservations;

[ApiController]
[Route("api/reservations")]
[Authorize]
public sealed class ReservationsController(
    ReservationService service,
    ReservationQueries queries,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Đặt giữ sách trực tuyến (CONTRACT_MAPPING #21, FR-RES-01, BR-04, BR-15, BR-38, BR-39).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<ReservationDto>> Create([FromBody] CreateReservationRequest request, CancellationToken ct)
    {
        if (request.BookId <= 0)
        {
            throw ApiException.Validation(new Dictionary<string, string[]>
            {
                [nameof(CreateReservationRequest.BookId)] = ["Mã đầu sách phải là số nguyên dương."]
            });
        }

        var created = (await service.CreateAsync(currentUser.UserId, request.BookId, ct)).GetOrThrow();
        return StatusCode(StatusCodes.Status201Created, await LoadDtoAsync(created.ReservationId, ct));
    }

    /// <summary>Danh sách đơn đặt giữ của độc giả đang đăng nhập (CONTRACT_MAPPING #22, FR-RES-03).</summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<PagedResult<ReservationDto>>> Mine([FromQuery] ReservationSearchQuery query, CancellationToken ct)
    {
        await service.ExpireOverdueBeforeReadAsync(ct); // BR-04: không hiện đơn quá hạn là "Pending"
        return Ok(await queries.GetPagedAsync(query, currentUser.UserId, ct));
    }

    /// <summary>Độc giả hủy đơn đặt giữ của mình (CONTRACT_MAPPING #23, FR-RES-04, BR-04, BR-09, D-10).</summary>
    [HttpDelete("{id:int}/cancel")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<ReservationDto>> Cancel(int id, CancellationToken ct)
    {
        var cancelled = (await service.CancelAsync(currentUser.UserId, id, ct)).GetOrThrow();
        return Ok(await LoadDtoAsync(cancelled.ReservationId, ct));
    }

    /// <summary>Danh sách đơn đặt giữ cho thủ thư (CONTRACT_MAPPING #24, FR-RES-05).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<PagedResult<ReservationDto>>> List([FromQuery] ReservationSearchQuery query, CancellationToken ct)
    {
        await service.ExpireOverdueBeforeReadAsync(ct); // BR-04: hàng đợi của thủ thư không chứa đơn đã quá hạn
        return Ok(await queries.GetPagedAsync(query, readerId: null, ct));
    }

    /// <summary>Thủ thư xác nhận đơn đặt giữ (CONTRACT_MAPPING #25, FR-RES-05, BR-14).</summary>
    [HttpPut("{id:int}/confirm")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<ReservationDto>> Confirm(int id, CancellationToken ct)
    {
        var confirmed = (await service.ConfirmAsync(id, currentUser.UserId, ct)).GetOrThrow();
        return Ok(await LoadDtoAsync(confirmed.ReservationId, ct));
    }

    /// <summary>Thủ thư từ chối đơn đặt giữ và hoàn tồn (CONTRACT_MAPPING #26, FR-RES-05, BR-09, BR-14).</summary>
    [HttpPut("{id:int}/reject")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<ReservationDto>> Reject(int id, CancellationToken ct)
    {
        var rejected = (await service.RejectAsync(id, currentUser.UserId, ct)).GetOrThrow();
        return Ok(await LoadDtoAsync(rejected.ReservationId, ct));
    }

    private async Task<ReservationDto> LoadDtoAsync(int reservationId, CancellationToken ct)
        => await queries.GetByIdAsync(reservationId, ct)
            ?? throw new InvalidOperationException($"Không đọc lại được đơn đặt giữ {reservationId}.");
}
