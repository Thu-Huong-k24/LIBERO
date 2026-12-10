using System.Net;
using System.Security.Claims;
using LIBERO.Api.Security;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Http;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>Giả lập request hiện tại (người dùng, IP, User-Agent) cho các dịch vụ đọc <see cref="ICurrentUser"/> và <see cref="IHttpContextAccessor"/>.</summary>
public static class TestHttp
{
    public sealed class Accessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    /// <summary>Request của người dùng đã đăng nhập (<paramref name="userId"/> khác null), hoặc ẩn danh.</summary>
    public static Accessor Request(int? userId = null, UserRole role = UserRole.Reader, string? ip = null, string? userAgent = null)
    {
        var context = new DefaultHttpContext();
        if (userId is not null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(LiberoClaims.Subject, userId.Value.ToString()), new Claim(LiberoClaims.Role, role.ToString())],
                authenticationType: "test"));
        }

        if (ip is not null)
            context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        if (userAgent is not null)
            context.Request.Headers.UserAgent = userAgent;
        return new Accessor { HttpContext = context };
    }

    /// <summary>Không có request (job nền).</summary>
    public static Accessor NoRequest() => new();

    public static ICurrentUser CurrentUser(Accessor accessor) => new CurrentUser(accessor);
}
