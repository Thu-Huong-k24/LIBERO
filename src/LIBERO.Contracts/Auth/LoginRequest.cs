namespace LIBERO.Contracts.Auth;

/// <summary>Đăng nhập (UC-01). Định danh là Email hoặc mã người dùng (SDD SD-01).</summary>
public sealed class LoginRequest
{
    public required string Identifier { get; init; }

    public required string Password { get; init; }
}
