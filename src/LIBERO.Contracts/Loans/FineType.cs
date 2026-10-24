using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Loans;

/// <summary>Loại khoản phạt (SDD Fines.FineType): quá hạn (BR-05) hoặc hỏng/mất (BR-06).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FineType
{
    Overdue,
    Damaged,
    Lost
}
