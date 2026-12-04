using LIBERO.Contracts.Users;

namespace LIBERO.Api.Domain;

/// <param name="ActiveLoanCount">Số sách đang mượn, tính cả sách quá hạn chưa trả (BR-01).</param>
/// <param name="OverdueLoanCount">Số phiếu ở trạng thái Overdue (BR-07 điều kiện 5, BR-17).</param>
/// <param name="UnpaidFineAmount">Tổng nợ phạt chưa thu (BR-05).</param>
public sealed record BorrowEligibilityContext(
    UserStatus Status, int ActiveLoanCount, int OverdueLoanCount, decimal UnpaidFineAmount);

public static class BorrowEligibility
{
    /// <summary>
    /// Điều kiện mượn tại quầy (BR-07, BR-12), kiểm theo thứ tự cố định của D-04: khóa → nợ phạt → quá hạn → hạn mức.
    /// Trả vi phạm đầu tiên gặp, hoặc <c>null</c> nếu đủ điều kiện. Mọi vi phạm ở đây là 409 (D-04, CONTRACT_MAPPING #32–33).
    /// </summary>
    /// <param name="requestedCount">Số cuốn muốn mượn thêm: 1 khi "Kiểm tra thẻ", n khi lập phiếu cho n cuốn.</param>
    public static RuleViolation? Check(BorrowEligibilityContext reader, BusinessParameters parameters, int requestedCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestedCount);

        if (reader.Status == UserStatus.Locked)
            return Violations.AccountLocked(ViolationKind.Conflict, forCounterStaff: true);
        if (reader.UnpaidFineAmount > 0)
            return Violations.UnpaidFines(reader.UnpaidFineAmount, forCounterStaff: true);
        if (reader.OverdueLoanCount > 0)
            return Violations.OverdueLoans(reader.OverdueLoanCount);
        if (reader.ActiveLoanCount + requestedCount > parameters.MaxBooks)
            return Violations.LoanLimitExceeded(reader.ActiveLoanCount, requestedCount, parameters.MaxBooks);
        return null;
    }

    /// <summary>BR-12: MaximumAdditionalBooks = MaxBooks − đang mượn − phiếu tạm (không âm).</summary>
    public static int MaximumAdditionalBooks(int activeLoanCount, int cartCount, BusinessParameters parameters)
        => Math.Max(0, parameters.MaxBooks - activeLoanCount - cartCount);
}
