using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;

namespace LIBERO.Api.Domain;

/// <summary>Một khoản phạt sẽ được tạo khi trả sách. <see cref="Amount"/> luôn &gt; 0 (BR-40).</summary>
public sealed record FineLine(FineType Type, decimal Amount);

/// <summary>Kết quả tính toán khi thủ thư xác nhận trả một cuốn (UC-11).</summary>
/// <param name="OverdueDays">Số ngày lịch trễ (BR-05); 0 nếu đúng hạn.</param>
/// <param name="Fines">Rỗng nếu không phát sinh; có thể gồm cả phạt quá hạn và đền bù (SRS 4.4 "Tổng thu").</param>
/// <param name="Copy">Chuyển trạng thái của bản sao và tác động tồn kho (BR-09, BR-18).</param>
public sealed record ReturnSettlement(int OverdueDays, IReadOnlyList<FineLine> Fines, CopyTransition Copy)
{
    /// <summary>Tổng thu khi trả = phạt quá hạn + đền bù (nhánh nào không phát sinh thì bằng 0).</summary>
    public decimal Total => Fines.Sum(f => f.Amount);
}

public static class FineRules
{
    /// <summary>BR-06: đền bù = 100% giá sách + phí xử lý 20.000 ₫.</summary>
    public static decimal Compensation(decimal bookPrice)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bookPrice);
        return bookPrice + BusinessParameters.ProcessingFee;
    }

    /// <summary>
    /// Tính phạt và đổi trạng thái bản sao khi trả (BR-05, BR-06, BR-09, BR-18). Chỉ tạo <see cref="FineLine"/> khi số tiền &gt; 0.
    /// Good → bản sao Available và +1 tồn; Damaged/Lost → bản sao Withdrawn, không cộng lại tồn.
    /// </summary>
    public static ReturnSettlement SettleReturn(
        DateTimeOffset dueDate, DateTimeOffset returnedAt, ReturnCondition condition, decimal bookPrice, decimal fineRate)
    {
        var overdueDays = LoanRules.OverdueDays(dueDate, returnedAt);
        var fines = new List<FineLine>();

        var late = LoanRules.LateFine(overdueDays, fineRate);
        if (late > 0) fines.Add(new FineLine(FineType.Overdue, late));

        switch (condition)
        {
            case ReturnCondition.Damaged:
                fines.Add(new FineLine(FineType.Damaged, Compensation(bookPrice)));
                break;
            case ReturnCondition.Lost:
                fines.Add(new FineLine(FineType.Lost, Compensation(bookPrice)));
                break;
            case ReturnCondition.Good:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(condition), condition, null);
        }

        var copyEvent = condition == ReturnCondition.Good ? CopyEvent.ReturnGood : CopyEvent.ReturnDamagedOrLost;
        // Bản sao đang Borrowed là điều kiện đã được kiểm ở tầng dịch vụ; ở đây chỉ cần kết quả chuyển trạng thái.
        var copy = CopyStateMachine.Apply(CopyStatus.Borrowed, copyEvent).Value;

        return new ReturnSettlement(overdueDays, fines, copy);
    }
}
