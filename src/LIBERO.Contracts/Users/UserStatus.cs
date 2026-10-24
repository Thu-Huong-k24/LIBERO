using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Users;

/// <summary>
/// Trạng thái tài khoản (BR-28, BR-29, SDD Users.Status).
/// SRS gốc dùng "Banned"; BR/SDD dùng "Locked" — contract theo BR/SDD.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UserStatus
{
    Active,
    Locked
}
