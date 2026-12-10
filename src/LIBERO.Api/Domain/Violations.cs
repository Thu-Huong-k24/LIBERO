using System.Globalization;
using LIBERO.Contracts.Common;

namespace LIBERO.Api.Domain;

/// <summary>
/// Nơi duy nhất tạo <see cref="RuleViolation"/>: mã lỗi là hằng của <see cref="ApiErrorCodes"/> (D-02), thông báo tiếng Việt
/// theo BR (BR-29, BR-39…). Không để service tự viết chuỗi lỗi.
/// </summary>
public static class Violations
{
    /// <summary>Định dạng tiền VNĐ, dấu chấm phân cách hàng nghìn, không phụ thuộc culture của máy (vd. "50.000 ₫").</summary>
    public static string Money(decimal amount)
        => string.Format(CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + " ₫";

    // ---- Không tìm thấy (BR-43) ----
    public static RuleViolation ReaderNotFound() => new(ViolationKind.NotFound, null, "Không tìm thấy tài khoản.");
    public static RuleViolation BookNotFound() => new(ViolationKind.NotFound, null, "Không tìm thấy sách.");
    public static RuleViolation ReservationNotFound() => new(ViolationKind.NotFound, null, "Không tìm thấy đơn đặt giữ.");
    public static RuleViolation CopyNotFound() => new(ViolationKind.NotFound, null, "Không tìm thấy bản sao sách.");
    public static RuleViolation LoanNotFound() => new(ViolationKind.NotFound, null, "Không tìm thấy phiếu mượn.");
    public static RuleViolation FineNotFound() => new(ViolationKind.NotFound, null, "Không tìm thấy khoản phạt.");

    // ---- Quyền sở hữu (BR-32, BR-42) ----
    public static RuleViolation NotReservationOwner()
        => new(ViolationKind.Forbidden, null, "Bạn không có quyền thao tác trên đơn đặt giữ của người khác.");

    public static RuleViolation NotLoanOwner()
        => new(ViolationKind.Forbidden, null, "Bạn không có quyền gia hạn phiếu mượn của người khác.");

    // ---- Tài khoản và công nợ (BR-05, BR-07, BR-29) ----

    /// <summary>BR-29, nội dung hiển thị cho độc giả. <paramref name="kind"/>: 403 ở đặt giữ (#21), 409 ở kiểm tra mượn (D-04).</summary>
    public static RuleViolation AccountLocked(ViolationKind kind, bool forCounterStaff = false)
        => new(kind, ApiErrorCodes.AccountLocked,
            forCounterStaff ? "Tài khoản độc giả đang bị khóa." : "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin");

    public static RuleViolation UnpaidFines(decimal amount, bool forCounterStaff)
        => new(ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines,
            forCounterStaff
                ? $"Tài khoản nợ phạt {Money(amount)}. Cần thanh toán trước khi mượn."
                : "Bạn đang nợ tiền phạt. Vui lòng thanh toán trực tiếp tại quầy thủ thư trước khi đặt sách mới.");

    public static RuleViolation OverdueLoans(int count)
        => new(ViolationKind.Conflict, ApiErrorCodes.ReaderHasOverdueLoans,
            $"Độc giả có {count} sách quá hạn chưa trả. Cần trả sách trước khi mượn thêm.");

    public static RuleViolation LoanLimitExceeded(int active, int requested, int max)
        => new(ViolationKind.Conflict, ApiErrorCodes.LoanLimitExceeded,
            $"Vượt hạn mức mượn: tối đa {max} cuốn cùng lúc (đang mượn {active}, muốn mượn thêm {requested}).");

    // ---- Đặt giữ (BR-15, BR-39) ----
    public static RuleViolation DuplicateReservation()
        => new(ViolationKind.Conflict, ApiErrorCodes.DuplicateReservation,
            "Bạn đã đặt giữ cuốn sách này và đơn vẫn còn hiệu lực.");

    public static RuleViolation BookUnavailable()
        => new(ViolationKind.Conflict, ApiErrorCodes.BookUnavailable,
            "Sách hiện đã hết bản sao khả dụng nên không thể đặt giữ.");

    /// <summary>BR-39: nội dung do SRS quy định.</summary>
    public static RuleViolation ConcurrencyConflict()
        => new(ViolationKind.Conflict, ApiErrorCodes.ConcurrencyConflict,
            "Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác");

    public static RuleViolation CopyNotAvailable()
        => new(ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable, "Bản sao không còn khả dụng.");

    public static RuleViolation ReservationNotActionable()
        => new(ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable,
            "Đơn đặt giữ không còn ở trạng thái phù hợp để thực hiện thao tác này.");

    public static RuleViolation ReservationExpired()
        => new(ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable,
            "Đơn đặt giữ đã hết hạn nên không thể thực hiện thao tác này.");

    // ---- Phiếu mượn, gia hạn (BR-03, BR-16) ----
    public static RuleViolation LoanAlreadyReturned()
        => new(ViolationKind.Conflict, ApiErrorCodes.LoanAlreadyReturned, "Phiếu mượn này đã được trả.");

    public static RuleViolation RenewalLimitReached()
        => new(ViolationKind.Conflict, ApiErrorCodes.RenewalLimitReached, "Mỗi lượt mượn chỉ được gia hạn 1 lần.");

    public static RuleViolation LoanOverdue()
        => new(ViolationKind.Conflict, ApiErrorCodes.LoanOverdue,
            "Sách đã quá hạn nên không thể gia hạn. Vui lòng trả sách tại quầy thủ thư.");

    public static RuleViolation RenewBlockedByFines()
        => new(ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines,
            "Tài khoản đang nợ tiền phạt. Vui lòng thanh toán tại quầy thủ thư trước khi gia hạn.");

    public static RuleViolation BookReservedByOthers()
        => new(ViolationKind.Conflict, ApiErrorCodes.BookReservedByOthers,
            "Sách đang được độc giả khác đặt giữ nên không thể gia hạn.");

    public static RuleViolation FineAlreadyPaid()
        => new(ViolationKind.Conflict, ApiErrorCodes.FineAlreadyPaid,
            "Khoản phạt này đã được thanh toán.");
}
