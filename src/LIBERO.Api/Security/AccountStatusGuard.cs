using System.Globalization;
using System.Security.Claims;
using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Security;

/// <summary>Trạng thái và vai trò hiện tại của một tài khoản, đọc từ nguồn dữ liệu thật.</summary>
public sealed record AccountState(UserStatus Status, UserRole Role);

/// <summary>Đọc trạng thái và vai trò hiện tại của tài khoản từ nguồn dữ liệu thật (không tin claim trong token, D-27, BR-34).</summary>
public interface IAccountStatusReader
{
    /// <summary>Trạng thái và vai trò hiện tại của người dùng, hoặc <c>null</c> nếu tài khoản không còn tồn tại.</summary>
    Task<AccountState?> GetAccountAsync(int userId, CancellationToken ct = default);
}

public sealed class DbAccountStatusReader(LiberoDbContext db) : IAccountStatusReader
{
    public async Task<AccountState?> GetAccountAsync(int userId, CancellationToken ct = default)
        => await db.Users.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new AccountState(u.Status, u.Role))
            .SingleOrDefaultAsync(ct);
}

/// <summary>
/// D-27 (BE-003): token đã ký hợp lệ vẫn bị từ chối nếu tài khoản bị khóa, đã bị xóa hoặc đã đổi vai trò (BR-34) kể từ lúc phát token.
/// Kiểm tra ở <c>OnTokenValidated</c> cho <b>mọi</b> request mang token hợp lệ, không cache, nên khóa tài khoản có hiệu lực
/// ngay ở request kế tiếp (BR-28). Khóa → 403 <c>ACCOUNT_LOCKED</c>; tài khoản không còn → 401; lỗi khi đọc DB → 500
/// (đóng, không cho qua khi không kiểm chứng được).
/// Vai trò trong token khác <c>users.role</c> (nâng hay hạ quyền đều vậy) → 401, không có mã lỗi riêng; client đăng nhập lại để nhận token mới.
/// Khóa tài khoản được xét trước vai trò. Endpoint <c>[AllowAnonymous]</c> không bị ảnh hưởng.
/// </summary>
public static class AccountStatusGuard
{
    private const string LockedItemKey = "libero.account-locked";

    public static JwtBearerEvents CreateEvents() => new()
    {
        OnTokenValidated = ValidateAccountAsync,
        OnChallenge = WriteLockedResponseAsync
    };

    private static async Task ValidateAccountAsync(TokenValidatedContext context)
    {
        var sub = context.Principal?.FindFirst(LiberoClaims.Subject)?.Value;
        if (!int.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
        {
            context.Fail("Token thiếu hoặc sai claim sub.");
            return;
        }

        var reader = context.HttpContext.RequestServices.GetRequiredService<IAccountStatusReader>();
        var account = await reader.GetAccountAsync(userId, context.HttpContext.RequestAborted);

        if (account is null)
        {
            context.Fail("Tài khoản không còn tồn tại.");
        }
        else if (account.Status != UserStatus.Active)
        {
            // Fail() thường dẫn tới 401; đánh dấu để OnChallenge trả 403 ACCOUNT_LOCKED đúng D-27.
            context.HttpContext.Items[LockedItemKey] = true;
            context.Fail("Tài khoản đã bị khóa.");
        }
        else if (!RoleMatches(context.Principal, account.Role))
        {
            // BR-34: Admin đã đổi vai trò kể từ lúc phát token. Token cũ không còn đúng quyền → 401 để client đăng nhập lại.
            context.Fail("Vai trò trong token không còn khớp với tài khoản.");
        }
    }

    private static bool RoleMatches(ClaimsPrincipal? principal, UserRole current)
        => Enum.TryParse<UserRole>(principal?.FindFirst(LiberoClaims.Role)?.Value, ignoreCase: false, out var inToken)
           && inToken == current;

    private static Task WriteLockedResponseAsync(JwtBearerChallengeContext context)
    {
        if (!context.HttpContext.Items.ContainsKey(LockedItemKey))
            return Task.CompletedTask;

        context.HandleResponse();
        return ApiErrorWriter.WriteAsync(context.HttpContext, new ApiError
        {
            Status = StatusCodes.Status403Forbidden,
            Message = Violations.AccountLocked(ViolationKind.Forbidden).Message,
            Code = ApiErrorCodes.AccountLocked
        });
    }
}
