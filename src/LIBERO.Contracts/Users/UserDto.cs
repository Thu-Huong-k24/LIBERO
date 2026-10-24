namespace LIBERO.Contracts.Users;

/// <summary>
/// Thông tin người dùng dùng chung (hồ sơ cá nhân, thông tin độc giả).
/// KHÔNG chứa mật khẩu, hash, token, OTP hay bộ đếm đăng nhập sai.
/// </summary>
public class UserDto
{
    public required int UserId { get; init; }

    /// <summary>Mã người dùng, đồng thời là mã thẻ độc giả (BR-26, BR-33).</summary>
    public required string UserCode { get; init; }

    public required string FullName { get; init; }

    public required string Email { get; init; }

    public string? Phone { get; init; }

    /// <summary>CCCD / thẻ sinh viên. Nullable theo SDD (SRS gốc ghi NOT NULL).</summary>
    public string? IdentityNumber { get; init; }

    public required UserRole Role { get; init; }

    public required UserStatus Status { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
