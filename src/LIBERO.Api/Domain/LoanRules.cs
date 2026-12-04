namespace LIBERO.Api.Domain;

/// <summary>
/// Công thức thời gian và phạt của mượn/trả (SRS 4.4, BR-02, BR-05, BR-17). Hạn trả/hết hạn là thời điểm tuyệt đối;
/// "số ngày trễ" tính theo ngày lịch giờ Việt Nam (D-05, D-19) nên không đổi theo múi giờ của máy chủ.
/// </summary>
public static class LoanRules
{
    /// <summary>BR-02: DueDate = BorrowDate + LoanDays.</summary>
    public static DateTimeOffset DueDate(DateTimeOffset borrowedAt, int loanDays)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(loanDays);
        return borrowedAt.AddDays(loanDays);
    }

    /// <summary>BR-05: OverdueDays = max(0, ngày(trả) − ngày(DueDate)). Trả trong chính ngày DueDate thì bằng 0.</summary>
    public static int OverdueDays(DateTimeOffset dueDate, DateTimeOffset returnedAt)
        => Math.Max(0, VietnamCalendar.DaysBetween(dueDate, returnedAt));

    /// <summary>Quá hạn khi ngày lịch hiện tại đã sau ngày DueDate (cùng quy tắc với <see cref="OverdueDays"/>).</summary>
    public static bool IsOverdue(DateTimeOffset dueDate, DateTimeOffset now) => OverdueDays(dueDate, now) > 0;

    /// <summary>BR-05: FineLate = OverdueDays × FineRate (mỗi cuốn).</summary>
    public static decimal LateFine(int overdueDays, decimal fineRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(overdueDays);
        ArgumentOutOfRangeException.ThrowIfNegative(fineRate);
        return overdueDays * fineRate;
    }

    /// <summary>BR-17: phạt tạm tính của phiếu Overdue, chỉ để hiển thị (chưa phải bản ghi Fine).</summary>
    public static decimal ProvisionalFine(DateTimeOffset dueDate, DateTimeOffset now, decimal fineRate)
        => LateFine(OverdueDays(dueDate, now), fineRate);

    /// <summary>
    /// Trạng thái phiếu tại thời điểm <paramref name="now"/> (BR-17: job hằng ngày hoặc truy vấn phát hiện).
    /// Idempotent: Overdue/Returned giữ nguyên.
    /// </summary>
    public static LIBERO.Contracts.Loans.LoanStatus StatusAt(
        LIBERO.Contracts.Loans.LoanStatus current, DateTimeOffset dueDate, DateTimeOffset now)
        => current == LIBERO.Contracts.Loans.LoanStatus.Borrowed && IsOverdue(dueDate, now)
            ? LIBERO.Contracts.Loans.LoanStatus.Overdue
            : current;
}
