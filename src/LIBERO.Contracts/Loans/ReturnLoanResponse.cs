namespace LIBERO.Contracts.Loans;

/// <summary>
/// Kết quả trả sách. Một phiếu có thể phát sinh nhiều khoản phạt (quá hạn + hỏng/mất — SDD §3.4),
/// danh sách rỗng nếu không có phạt. Dùng để in biên nhận (UC-11 bước 8). ĐỀ XUẤT: SDD chỉ ghi "200".
/// </summary>
public sealed class ReturnLoanResponse
{
    public required LoanDto Loan { get; init; }

    public required IReadOnlyList<FineDto> Fines { get; init; }
}
