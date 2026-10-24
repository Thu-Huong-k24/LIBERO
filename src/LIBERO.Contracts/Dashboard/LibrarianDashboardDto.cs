using LIBERO.Contracts.Books;
using LIBERO.Contracts.Reservations;

namespace LIBERO.Contracts.Dashboard;

/// <summary>Tổng quan thủ thư (SCR-11, FR-RPT-01).</summary>
public sealed class LibrarianDashboardDto
{
    public required int BorrowsToday { get; init; }

    public required int ReturnsToday { get; init; }

    public required int PendingReservationCount { get; init; }

    public required int OverdueLoanCount { get; init; }

    /// <summary>Bảng đơn đặt giữ chờ xác nhận (Mã, Độc giả, Sách, Còn lại).</summary>
    public required IReadOnlyList<ReservationDto> PendingReservations { get; init; }

    /// <summary>Bảng sách sắp hết kho: N ≤ 3 (BR-08).</summary>
    public required IReadOnlyList<BookSummaryDto> LowStockBooks { get; init; }
}
