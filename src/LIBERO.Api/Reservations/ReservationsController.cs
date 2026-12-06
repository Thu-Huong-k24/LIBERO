using LIBERO.Api.Auth;
using LIBERO.Api.Middleware;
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
        var dto = await queries.GetByIdAsync(created.ReservationId, ct)
            ?? throw new InvalidOperationException($"Không đọc lại được đơn đặt giữ {created.ReservationId} vừa tạo.");

        return StatusCode(StatusCodes.Status201Created, dto);
    }
}

