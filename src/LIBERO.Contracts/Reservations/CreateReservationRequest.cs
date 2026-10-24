namespace LIBERO.Contracts.Reservations;

/// <summary>Đặt giữ sách (UC-06, SDD "POST /api/reservations {bookId}"). UserId lấy từ token.</summary>
public sealed class CreateReservationRequest
{
    public required int BookId { get; init; }
}
