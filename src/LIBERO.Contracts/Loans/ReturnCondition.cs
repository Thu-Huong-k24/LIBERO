using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Loans;

/// <summary>Tình trạng sách khi trả tại quầy (UC-11, SDD Loans.ReturnCondition).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReturnCondition
{
    Good,
    Damaged,
    Lost
}
