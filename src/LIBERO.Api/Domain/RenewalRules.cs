using LIBERO.Contracts.Loans;

namespace LIBERO.Api.Domain;

/// <param name="ReaderHasUnpaidFines">Độc giả đang nợ tiền phạt (điều kiện 3).</param>
/// <param name="BookReservedByOthers">Đầu sách có đơn Pending/Confirmed của người khác (điều kiện 4).</param>
public sealed record RenewalContext(
    LoanStatus Status,
    int RenewCount,
    DateTimeOffset DueDate,
    DateTimeOffset Now,
    bool ReaderHasUnpaidFines,
    bool BookReservedByOthers);

public sealed record RenewalOutcome(DateTimeOffset NewDueDate, int NewRenewCount);

public static class RenewalRules
{
    /// <summary>
    /// BR-03: gia hạn 1 lần/lượt mượn, +7 ngày tính từ DueDate cũ. Kiểm theo thứ tự (1) RenewCount, (2) chưa quá hạn,
    /// (3) không nợ phạt, (4) chưa có người khác đặt giữ. Vi phạm → 409 và không đổi DueDate/RenewCount.
    /// "Quá hạn" theo ngày lịch giờ Việt Nam: gia hạn ngay trong ngày DueDate vẫn được (cùng quy tắc OverdueDays = 0).
    /// </summary>
    public static Result<RenewalOutcome> Evaluate(RenewalContext c)
    {
        if (c.Status == LoanStatus.Returned) return Violations.LoanAlreadyReturned();
        if (c.RenewCount >= BusinessParameters.MaxRenewals) return Violations.RenewalLimitReached();
        if (c.Status == LoanStatus.Overdue || LoanRules.IsOverdue(c.DueDate, c.Now)) return Violations.LoanOverdue();
        if (c.ReaderHasUnpaidFines) return Violations.RenewBlockedByFines();
        if (c.BookReservedByOthers) return Violations.BookReservedByOthers();

        return new RenewalOutcome(c.DueDate.AddDays(BusinessParameters.RenewDays), c.RenewCount + 1);
    }

    /// <summary>Cờ <c>CanRenew</c> của <c>LoanDto</c> (nút "Gia hạn" bật/tắt); server vẫn kiểm lại khi gọi API.</summary>
    public static bool CanRenew(RenewalContext c) => Evaluate(c).IsSuccess;
}
