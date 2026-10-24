using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Notifications;

/// <summary>Mức thông báo (BR-25, SDD Notifications.Type). "Error" hiển thị nhãn "Quan trọng".</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationType
{
    Error,
    Warning,
    Success,
    Info
}
