using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Đặt giữ sách (UC-06, UC-07). Giữ tối đa 72 giờ (BR-04); đặt giữ giảm, hủy tăng số bản sao khả dụng (BR-09).</summary>
public interface IReservationService
{
    /// <summary>Đơn đặt giữ của độc giả, mới nhất trước. Đơn quá 72 giờ tự chuyển sang Hết hạn.</summary>
    Task<ServiceResult<IReadOnlyList<Reservation>>> GetReservationsAsync(string userId, ReservationQuery query, CancellationToken cancellationToken = default);

    /// <summary>Đơn còn hiệu lực của độc giả cho một đầu sách (null nếu không có).</summary>
    Task<ServiceResult<Reservation?>> GetActiveReservationAsync(string userId, string bookId, CancellationToken cancellationToken = default);

    /// <summary>Toàn bộ đơn đặt giữ của mọi độc giả cho thủ thư; đơn chờ xác nhận lên đầu.</summary>
    Task<ServiceResult<IReadOnlyList<Reservation>>> GetAllReservationsAsync(ReservationQuery query, CancellationToken cancellationToken = default);

    /// <summary>Thủ thư xác nhận đơn đang chờ (Pending thành Confirmed).</summary>
    Task<ServiceResult> ConfirmAsync(string reservationId, CancellationToken cancellationToken = default);

    /// <summary>Thủ thư từ chối đơn đang chờ; sách trả về kho (BR-09).</summary>
    Task<ServiceResult> RejectAsync(string reservationId, CancellationToken cancellationToken = default);

    Task<ServiceResult<Reservation>> ReserveAsync(string userId, string bookId, CancellationToken cancellationToken = default);

    Task<ServiceResult> CancelAsync(string reservationId, CancellationToken cancellationToken = default);
}
