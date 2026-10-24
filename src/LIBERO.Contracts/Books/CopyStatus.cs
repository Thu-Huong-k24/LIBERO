using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Trạng thái lưu thông của bản sao vật lý (SDD BookCopies.Status, BR-18).
/// SRS gốc không có "Withdrawn"; BR/SDD bổ sung — contract theo BR/SDD.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CopyStatus
{
    Available,
    Reserved,
    Borrowed,
    Withdrawn
}
