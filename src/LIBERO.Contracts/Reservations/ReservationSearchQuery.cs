using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Reservations;

/// <summary>
/// Lọc đơn đặt giữ: thủ thư xem đơn cần xử lý (SDD "GET /api/reservations?status=Pending")
/// và độc giả xem đơn của mình ("GET /api/reservations/mine"). Phân trang là ĐỀ XUẤT.
/// </summary>
public sealed class ReservationSearchQuery : PagedQuery
{
    public ReservationStatus? Status { get; set; }
}
