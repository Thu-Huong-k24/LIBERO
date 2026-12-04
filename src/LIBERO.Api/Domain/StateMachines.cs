using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;

namespace LIBERO.Api.Domain;

// ===== Bản sao (BookCopy.Status): CONTRACT_MAPPING §5, SRS hình 6 =====

public enum CopyEvent
{
    /// <summary>Đặt giữ thành công: Available → Reserved.</summary>
    Reserve,
    /// <summary>Hủy / từ chối / hết hạn đơn: Reserved → Available.</summary>
    ReleaseReservation,
    /// <summary>Mượn từ đơn Confirmed của đúng độc giả (BR-13): Reserved → Borrowed.</summary>
    BorrowFromReservation,
    /// <summary>Mượn tại quầy: Available → Borrowed.</summary>
    BorrowAtCounter,
    /// <summary>Trả, tình trạng Good: Borrowed → Available.</summary>
    ReturnGood,
    /// <summary>Trả, tình trạng Damaged hoặc Lost: Borrowed → Withdrawn (BR-18).</summary>
    ReturnDamagedOrLost
}

/// <param name="To">Trạng thái mới của bản sao.</param>
/// <param name="AvailableDelta">Thay đổi của <c>AvailableCopies</c> (BR-09): -1, 0 hoặc +1.</param>
public readonly record struct CopyTransition(CopyStatus To, int AvailableDelta);

public static class CopyStateMachine
{
    public static Result<CopyTransition> Apply(CopyStatus from, CopyEvent ev)
    {
        switch (ev, from)
        {
            case (CopyEvent.Reserve, CopyStatus.Available):
                return new CopyTransition(CopyStatus.Reserved, -1);
            case (CopyEvent.BorrowAtCounter, CopyStatus.Available):
                return new CopyTransition(CopyStatus.Borrowed, -1);
            // Bản đã trừ tồn khi đặt giữ, mượn từ đơn không trừ thêm lần nữa (BR-09).
            case (CopyEvent.BorrowFromReservation, CopyStatus.Reserved):
                return new CopyTransition(CopyStatus.Borrowed, 0);
            case (CopyEvent.ReleaseReservation, CopyStatus.Reserved):
                return new CopyTransition(CopyStatus.Available, +1);
            case (CopyEvent.ReturnGood, CopyStatus.Borrowed):
                return new CopyTransition(CopyStatus.Available, +1);
            case (CopyEvent.ReturnDamagedOrLost, CopyStatus.Borrowed):
                return new CopyTransition(CopyStatus.Withdrawn, 0);
        }

        // Thao tác "lấy" bản sao thất bại → bản sao không còn khả dụng; thao tác "nhả/trả" thất bại → bản sao đã bị
        // giao dịch khác đổi trạng thái trước (xung đột đồng thời, BR-39).
        return ev is CopyEvent.Reserve or CopyEvent.BorrowAtCounter or CopyEvent.BorrowFromReservation
            ? Violations.CopyNotAvailable()
            : Violations.ConcurrencyConflict();
    }
}

// ===== Đơn đặt giữ (Reservation.Status): SRS hình 4 =====

public enum ReservationEvent
{
    /// <summary>Thủ thư xác nhận: Pending → Confirmed (BR-14).</summary>
    Confirm,
    /// <summary>Thủ thư từ chối: Pending → Rejected, bản sao trả về kho.</summary>
    Reject,
    /// <summary>Độc giả hủy trước hạn: Pending/Confirmed → Cancelled.</summary>
    Cancel,
    /// <summary>Quá ReserveHours (job): Pending/Confirmed → Expired.</summary>
    Expire,
    /// <summary>Lập phiếu mượn từ bản đã giữ: Confirmed → Completed (BR-13).</summary>
    Complete
}

public static class ReservationStateMachine
{
    /// <summary>Trạng thái cuối không chuyển tiếp: 409 <c>RESERVATION_NOT_ACTIONABLE</c>.</summary>
    public static Result<ReservationStatus> Apply(ReservationStatus from, ReservationEvent ev)
    {
        ReservationStatus? to = (from, ev) switch
        {
            (ReservationStatus.Pending, ReservationEvent.Confirm) => ReservationStatus.Confirmed,
            (ReservationStatus.Pending, ReservationEvent.Reject) => ReservationStatus.Rejected,
            (ReservationStatus.Pending, ReservationEvent.Cancel) => ReservationStatus.Cancelled,
            (ReservationStatus.Confirmed, ReservationEvent.Cancel) => ReservationStatus.Cancelled,
            (ReservationStatus.Pending, ReservationEvent.Expire) => ReservationStatus.Expired,
            (ReservationStatus.Confirmed, ReservationEvent.Expire) => ReservationStatus.Expired,
            (ReservationStatus.Confirmed, ReservationEvent.Complete) => ReservationStatus.Completed,
            _ => null
        };
        return to is { } status ? status : Violations.ReservationNotActionable();
    }

    /// <summary>Đơn còn "mở" (Pending/Confirmed): đang giữ một bản sao và chặn đặt giữ trùng (BR-15).</summary>
    public static bool IsOpen(ReservationStatus status) => status is ReservationStatus.Pending or ReservationStatus.Confirmed;

    /// <summary>Sự kiện làm đơn rời khỏi trạng thái mở mà không mượn: bản sao phải được trả về kho (+1 tồn, BR-09).</summary>
    public static bool ReleasesCopy(ReservationEvent ev) => ev is ReservationEvent.Reject or ReservationEvent.Cancel or ReservationEvent.Expire;
}

// ===== Phiếu mượn (Loan.Status): SRS hình 5 =====

public enum LoanEvent
{
    /// <summary>Quá DueDate chưa trả (BR-17): Borrowed → Overdue.</summary>
    MarkOverdue,
    /// <summary>Thủ thư xác nhận trả: Borrowed/Overdue → Returned.</summary>
    Return
}

public static class LoanStateMachine
{
    public static Result<LoanStatus> Apply(LoanStatus from, LoanEvent ev)
    {
        LoanStatus? to = (from, ev) switch
        {
            (LoanStatus.Borrowed, LoanEvent.MarkOverdue) => LoanStatus.Overdue,
            (LoanStatus.Borrowed, LoanEvent.Return) => LoanStatus.Returned,
            (LoanStatus.Overdue, LoanEvent.Return) => LoanStatus.Returned,
            _ => null
        };
        // Phiếu đã trả không chuyển tiếp nữa. MarkOverdue lặp lại trên phiếu Overdue cũng bị từ chối;
        // job dùng LoanRules.StatusAt (idempotent) thay vì gọi trực tiếp.
        return to is { } status ? status : Violations.LoanAlreadyReturned();
    }
}
