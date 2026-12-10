using LIBERO.Api.Security;
using LIBERO.Contracts.Users;
using Microsoft.Extensions.Options;

namespace LIBERO.Api.Tests.Infrastructure;

public sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Phát token thật bằng <see cref="JwtTokenService"/> với cùng cấu hình của <see cref="ApiFactory"/>.</summary>
public static class TestTokens
{
    public static JwtOptions Options(string? key = null, int minutes = 480) => new()
    {
        Key = key ?? ApiFactory.TestKey,
        AccessTokenMinutes = minutes
    };

    public static string For(UserRole role, int userId = 1, string? key = null, int minutes = 480, DateTimeOffset? now = null)
        => Service(Options(key, minutes), now).CreateAccessToken(userId, role).Token;

    public static JwtTokenService Service(JwtOptions options, DateTimeOffset? now = null)
        => new(Microsoft.Extensions.Options.Options.Create(options), new FakeTimeProvider(now ?? DateTimeOffset.UtcNow));

    public static HttpRequestMessage Get(string url, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        return request;
    }
}
