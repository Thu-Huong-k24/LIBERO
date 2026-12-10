using System.Security.Claims;
using LIBERO.Contracts.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LIBERO.Api.Security;

/// <summary>Tên claim trong access token (D-A3): <c>sub</c> = UserId, <c>role</c> = <see cref="UserRole"/>, <c>jti</c>.</summary>
public static class LiberoClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string TokenId = "jti";
}

public sealed record IssuedToken(string Token, DateTimeOffset ExpiresAt, string TokenId);

public interface IJwtTokenService
{
    /// <summary>Phát access token HS256 cho người dùng đã xác thực. Không chứa mật khẩu hay dữ liệu cá nhân.</summary>
    IssuedToken CreateAccessToken(int userId, UserRole role);
}

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider) : IJwtTokenService
{
    private readonly JsonWebTokenHandler _handler = new();

    // Khóa ký dựng một lần: tránh mã hóa lại chuỗi khóa và tạo SymmetricSecurityKey mới ở mỗi token.
    private readonly SigningCredentials _signingCredentials = new(
        new SymmetricSecurityKey(options.Value.KeyBytes), SecurityAlgorithms.HmacSha256);

    public IssuedToken CreateAccessToken(int userId, UserRole role)
    {
        var jwt = options.Value;
        var now = timeProvider.GetUtcNow();
        var expires = now.AddMinutes(jwt.AccessTokenMinutes);
        var jti = Guid.NewGuid().ToString("N");

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(LiberoClaims.Subject, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(LiberoClaims.Role, role.ToString()),
                new Claim(LiberoClaims.TokenId, jti)
            ]),
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = _signingCredentials
        };

        return new IssuedToken(_handler.CreateToken(descriptor), expires, jti);
    }
}
