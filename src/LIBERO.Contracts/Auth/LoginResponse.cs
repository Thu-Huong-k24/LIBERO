using LIBERO.Contracts.Users;

namespace LIBERO.Contracts.Auth;

/// <summary>Kết quả đăng nhập: SDD SD-01 quy định "200 OK {token, role}".</summary>
public sealed class LoginResponse
{
    /// <summary>JWT Bearer chứa UserId và Role (SDD §3.9). Chỉ xuất hiện ở response này.</summary>
    public required string AccessToken { get; init; }

    public required UserRole Role { get; init; }
}
