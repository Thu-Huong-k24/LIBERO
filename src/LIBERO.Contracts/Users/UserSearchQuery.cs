using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Users;

/// <summary>Lọc danh sách người dùng của Admin (FR-USER-01, UC-04 bước 2).</summary>
public sealed class UserSearchQuery : PagedQuery
{
    /// <summary>Tìm theo mã / họ tên / email.</summary>
    public string? Query { get; set; }

    public UserRole? Role { get; set; }

    public UserStatus? Status { get; set; }
}
