using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Đặt giữ sách (UC-06, UC-07). Giữ tối đa 72 giờ (BR-04); đặt giữ giảm, hủy tăng số bản sao khả dụng (BR-09).</summary>
public interface IReservationService
{
    /// <summary>Đơn đặt giữ của độc giả, mới nhất trước. Đơn quá 72 giờ tự chuyển sang Hết hạn.</summary>
    Task<IReadOnlyList<Reservation>> GetReservationsAsync(string userId, ReservationQuery query, CancellationToken cancellationToken = default);

    /// <summary>Đơn còn hiệu lực của độc giả cho một đầu sách (null nếu không có).</summary>
    Task<Reservation?> GetActiveReservationAsync(string userId, string bookId, CancellationToken cancellationToken = default);

    Task<ServiceResult<Reservation>> ReserveAsync(string userId, string bookId, CancellationToken cancellationToken = default);

    Task<ServiceResult> CancelAsync(string reservationId, CancellationToken cancellationToken = default);
}
