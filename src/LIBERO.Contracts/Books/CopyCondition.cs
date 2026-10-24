using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Tình trạng vật lý của bản sao (SDD BookCopies.ConditionStatus).
/// SRS gốc chỉ có Good/Damaged/Lost; SDD thêm MinorDamage (prototype: "Hỏng nhẹ").
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CopyCondition
{
    Good,
    MinorDamage,
    Damaged,
    Lost
}
