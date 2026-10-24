using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Loans;

/// <summary>Trạng thái thu phạt bằng tiền mặt (BR-16, SDD Fines.Status).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FineStatus
{
    Unpaid,
    Paid
}
