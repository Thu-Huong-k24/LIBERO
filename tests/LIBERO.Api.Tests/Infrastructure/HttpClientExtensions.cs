using LIBERO.Contracts.Users;

namespace LIBERO.Api.Tests.Infrastructure;

public static class HttpClientExtensions
{
    /// <summary>
    /// Gắn Bearer token thật (phát bằng <c>JwtTokenService</c> với khóa test) cho vai trò và người dùng chỉ định,
    /// để test endpoint theo vai trò (401/403/truy cập chéo) không phải tự dựng token.
    /// </summary>
    public static HttpClient AsRole(this HttpClient client, UserRole role, int userId = 1)
    {
        client.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.For(role, userId));
        return client;
    }

    /// <summary>Bỏ Authorization: gọi như người chưa đăng nhập (401).</summary>
    public static HttpClient Anonymous(this HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }
}
