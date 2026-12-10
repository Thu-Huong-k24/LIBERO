using LIBERO.Api.Loans;
using LIBERO.Api.Reservations;

namespace LIBERO.Api.Jobs;

/// <summary>
/// Điểm vào của các tác vụ nền lưu thông theo lịch UC-20 / SRS §9.6 (BE-309). Chỉ điều phối: logic nghiệp vụ nằm ở module sở hữu dữ liệu
/// (<see cref="ReservationService"/>, <see cref="ReservationReminderService"/>, <see cref="LoanMaintenanceService"/>), để mọi chuyển trạng thái
/// phiếu/đơn đi qua máy trạng thái của module đó thay vì bị Jobs sửa thẳng trên entity.
/// </summary>
public sealed class CirculationJobRunner(
    ReservationService reservations,
    ReservationReminderService reservationReminders,
    LoanMaintenanceService loanMaintenance,
    ILogger<CirculationJobRunner> logger)
{
    /// <summary>FR-RES-06, BR-04, BR-09, BR-11: hủy đơn đặt giữ quá hạn, hoàn tồn, thông báo và email.</summary>
    public async Task<int> ExpireReservationsAsync(CancellationToken ct = default)
    {
        var result = await reservations.ExpireDueAsync(ct);
        if (!result.IsSuccess)
        {
            logger.LogWarning("Job hết hạn đặt giữ thất bại: {Code} {Message}", result.Violation!.Code, result.Violation.Message);
            return 0;
        }

        return result.Value;
    }

    /// <summary>FR-JOB-01, BR-17, BR-25: xem <see cref="LoanMaintenanceService.MarkOverdueLoansAsync"/>.</summary>
    public Task<int> MarkOverdueLoansAsync(CancellationToken ct = default) => loanMaintenance.MarkOverdueLoansAsync(ct);

    /// <summary>FR-NTF-03, BR-11: xem <see cref="LoanMaintenanceService.SendDueRemindersAsync"/>.</summary>
    public Task<int> SendDueRemindersAsync(CancellationToken ct = default) => loanMaintenance.SendDueRemindersAsync(ct);

    /// <summary>FR-NTF-03, BR-11: xem <see cref="ReservationReminderService.SendReservationExpiryRemindersAsync"/>.</summary>
    public Task<int> SendReservationExpiryRemindersAsync(CancellationToken ct = default)
        => reservationReminders.SendReservationExpiryRemindersAsync(ct);
}
