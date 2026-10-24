using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Users;

/// <summary>Vai trò người dùng (SDD Users.Role, BR-32). Truyền dưới dạng chuỗi JSON.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UserRole
{
    Reader,
    Librarian,
    Admin
}
