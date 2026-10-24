using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Reservations;

/// <summary>
/// Trạng thái đơn đặt giữ (BR spec §3, SDD Reservations.Status).
/// SRS gốc chỉ có Pending/Completed/Cancelled; BR-04, BR-13, BR-14 bổ sung — contract theo BR/SDD.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReservationStatus
{
    Pending,
    Confirmed,
    Completed,
    Cancelled,
    Rejected,
    Expired
}
