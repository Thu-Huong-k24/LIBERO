namespace LIBERO.Contracts.Loans;

/// <summary>Kết quả mượn thành công (SDD SD-05: "201 {loans}").</summary>
public sealed class CreateLoansResponse
{
    public required IReadOnlyList<LoanDto> Loans { get; init; }
}
