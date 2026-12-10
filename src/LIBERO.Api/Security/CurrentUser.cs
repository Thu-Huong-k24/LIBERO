using System.Globalization;
using LIBERO.Contracts.Users;

namespace LIBERO.Api.Security;

/// <summary>
/// Người dùng hiện tại lấy từ JWT. Request không nhận UserId (NFR-06): service luôn dùng accessor này.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Ném <see cref="InvalidOperationException"/> nếu chưa xác thực hoặc token thiếu/sai claim.</summary>
    int UserId { get; }

    UserRole Role { get; }
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int UserId
    {
        get
        {
            var sub = Principal?.FindFirst(LiberoClaims.Subject)?.Value;
            if (IsAuthenticated && int.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0)
                return id;
            throw new InvalidOperationException("Không có người dùng đã xác thực trong request hiện tại.");
        }
    }

    public UserRole Role
    {
        get
        {
            var role = Principal?.FindFirst(LiberoClaims.Role)?.Value;
            if (IsAuthenticated && Enum.TryParse<UserRole>(role, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed))
                return parsed;
            throw new InvalidOperationException("Không có vai trò hợp lệ trong request hiện tại.");
        }
    }
}
