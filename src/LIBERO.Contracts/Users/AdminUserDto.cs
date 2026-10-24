namespace LIBERO.Contracts.Users;

/// <summary>Dòng người dùng trong màn hình quản trị (UC-04): thêm thông tin khóa tài khoản.</summary>
public sealed class AdminUserDto : UserDto
{
    /// <summary>Lý do khóa (BR-30). Null khi tài khoản không bị khóa.</summary>
    public string? LockReason { get; init; }

    public DateTimeOffset? LockedAt { get; init; }
}
