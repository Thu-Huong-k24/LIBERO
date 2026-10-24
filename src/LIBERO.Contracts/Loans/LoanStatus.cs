using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Loans;

/// <summary>Trạng thái phiếu mượn (SDD Loans.Status).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LoanStatus
{
    Borrowed,
    Returned,
    Overdue
}
