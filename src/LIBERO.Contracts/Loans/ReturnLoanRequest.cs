namespace LIBERO.Contracts.Loans;

/// <summary>Xác nhận trả sách (UC-11 bước 4–6, SDD "POST /api/loans/{id}/return {condition, cashCollected}").</summary>
public sealed class ReturnLoanRequest
{
    public required ReturnCondition Condition { get; init; }

    /// <summary>Thủ thư đã thu tiền mặt: Fine → Paid; chưa thu: Fine → Unpaid (BR-16).</summary>
    public required bool CashCollected { get; init; }
}
