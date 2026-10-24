using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;

namespace LIBERO.Contracts.Dashboard;

/// <summary>Trang chủ độc giả (SCR-04, FR-LOAN-04).</summary>
public sealed class ReaderDashboardDto
{
    /// <summary>"Sách đang mượn (x / 5)".</summary>
    public required int ActiveLoanCount { get; init; }

    public required int MaxLoans { get; init; }

    /// <summary>"Đơn đặt giữ còn hiệu lực" (Pending/Confirmed).</summary>
    public required int ActiveReservationCount { get; init; }

    /// <summary>"Nợ phạt" (VNĐ).</summary>
    public required decimal UnpaidFineAmount { get; init; }

    /// <summary>Bảng "Sắp đến hạn trả": dùng <c>DueDate</c> và <c>OverdueDays</c> để hiển thị "Còn n ngày / Quá hạn n ngày".</summary>
    public required IReadOnlyList<LoanDto> DueSoonLoans { get; init; }

    /// <summary>Dải "Sách mới nhập".</summary>
    public required IReadOnlyList<BookSummaryDto> NewArrivals { get; init; }
}
