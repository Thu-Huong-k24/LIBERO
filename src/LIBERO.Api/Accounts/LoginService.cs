using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using LIBERO.Api.Security;

namespace LIBERO.Api.Accounts;

public interface ILoginService
{
    /// <summary>
    /// UC-01: xác thực bằng Email hoặc mã người dùng và mật khẩu, phát JWT.
    /// Sai thông tin → 401 <c>INVALID_CREDENTIALS</c> (tăng bộ đếm); tài khoản Locked → 403 <c>ACCOUNT_LOCKED</c> (BR-29);
    /// blank hoặc quá dài → 400 kèm <c>FieldErrors</c>.
    /// </summary>
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
}

/// <summary>Hằng số nghiệp vụ của đăng nhập (SRS 4.4: "Khóa tài khoản: 5 lần sai liên tiếp, hằng số").</summary>
public static class LoginRules
{
    /// <summary>
    /// BR-28: số lần đăng nhập sai liên tiếp thì khóa tài khoản. Là hằng số theo SRS 4.4, <b>không</b> đọc từ <c>system_configs</c>:
    /// khóa <c>MaxFailedLoginAttempts</c> trong <c>database/seed/0002_seed_reference_data.sql</c> hiện không có tác dụng, Admin đổi nó
    /// không làm thay đổi số lần này (D-34).
    /// </summary>
    public const int MaxFailedAttempts = 5;

    /// <summary>Chặn đầu vào quá lớn trước khi băm BCrypt (BCrypt chỉ dùng 72 byte đầu nên giới hạn này không làm mất mật khẩu hợp lệ).</summary>
    public const int PasswordMaxLength = 128;

    public const string InvalidCredentialsMessage = "Tên đăng nhập hoặc mật khẩu không chính xác";

    public const string LockReasonText = "Đăng nhập sai 5 lần liên tiếp";
}

/// <summary>
/// BE-101 (FR-AUTH-01/02/03, BR-28, BR-29). Mỗi lần thử với tài khoản có thật chạy trong một transaction khóa hàng
/// <c>users</c> (<c>SELECT … FOR UPDATE</c>): các lần thử đồng thời vào cùng một tài khoản được xếp hàng, bộ đếm không mất cập nhật
/// và đúng một lần thử đẩy bộ đếm lên 5 sẽ khóa tài khoản, tạo Audit và thông báo Admin đúng một lần.
/// Quy ước (D-34): kiểm mật khẩu trước khi xét khóa. Sai mật khẩu luôn là 401 (tài khoản đã khóa thì không tính thêm lần sai);
/// đúng mật khẩu mà tài khoản Locked mới là 403. Lần sai thứ 5 vẫn trả 401 và khóa tài khoản.
/// </summary>
public sealed class LoginService(
    LiberoDbContext db,
    IJwtTokenService tokens,
    TimeProvider time,
    IAuditLogWriter audit,
    INotificationService notifications,
    ILogger<LoginService> logger) : ILoginService
{
    // Băm giả để tốn cùng thời gian khi không có tài khoản, tránh lộ "tài khoản có tồn tại không" qua độ trễ.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("libero-dummy-password", workFactor: 12);

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var (identifier, password) = Validate(request);

        var email = identifier.ToLowerInvariant();
        var upperCode = identifier.ToUpperInvariant();
        var userId = await db.Users.AsNoTracking()
            .Where(u => u.Email == email || u.UserCode == identifier || u.UserCode == upperCode)
            .OrderBy(u => u.UserId)
            .Select(u => (long?)u.UserId)
            .FirstOrDefaultAsync(ct);

        if (userId is null)
        {
            VerifyPassword(password, DummyHash);
            throw InvalidCredentials();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Khóa hàng rồi mới đọc trạng thái: nạp giá trị mới nhất sau khi các lần thử đồng thời khác đã commit.
        var user = await db.LockUserAsync(userId.Value, ct);
        if (user is null)
        {
            VerifyPassword(password, DummyHash);
            throw InvalidCredentials();
        }

        // D-34: kiểm mật khẩu trước khi xét khóa, để người chưa biết mật khẩu không dò được tài khoản nào đang bị khóa.
        if (!VerifyPassword(password, user.PasswordHash))
        {
            // Tài khoản đã khóa: không tăng bộ đếm, không ghi thêm Audit/thông báo; chỉ báo sai thông tin.
            if (user.Status == UserStatus.Locked)
                throw InvalidCredentials();

            await RecordFailureAsync(user, ct);
            await tx.CommitAsync(ct); // lưu bộ đếm/khóa dù trả lỗi
            throw InvalidCredentials();
        }

        if (user.Status == UserStatus.Locked)
            throw ApiException.Forbidden(Violations.AccountLocked(ViolationKind.Forbidden).Message, ApiErrorCodes.AccountLocked);

        var now = time.GetUtcNow();
        user.FailedLoginCount = 0;
        user.LastLoginAt = now;
        user.UpdatedAt = now; // bảng users không có trigger cập nhật updated_at
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var token = tokens.CreateAccessToken(IdConversion.ToContract(user.UserId), user.Role);
        return new LoginResponse { AccessToken = token.Token, Role = user.Role };
    }

    private async Task RecordFailureAsync(User user, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        user.FailedLoginCount++;
        user.UpdatedAt = now; // bảng users không có trigger cập nhật updated_at

        if (user.FailedLoginCount >= LoginRules.MaxFailedAttempts)
        {
            user.Status = UserStatus.Locked;
            user.LockReason = LoginRules.LockReasonText;
            user.LockedAt = now;

            // BR-36: ghi Audit; người thực hiện là chính tài khoản (chưa có JWT nên phải đặt tường minh).
            audit.Add(new AuditEntry(
                AuditActions.AccountLocked,
                EntityType: "User",
                EntityId: user.UserCode,
                Details: new
                {
                    before = new { status = UserStatus.Active.ToString() },
                    after = new { status = UserStatus.Locked.ToString() },
                    note = LoginRules.LockReasonText
                },
                ActorUserId: IdConversion.ToContract(user.UserId)));

            // BR-28: báo mọi Admin đang hoạt động.
            await notifications.AddForRoleAsync(UserRole.Admin, new NotificationContent(
                NotificationType.Error,
                "Tài khoản bị khóa",
                $"Tài khoản {user.UserCode} ({user.FullName}) đã bị khóa do đăng nhập sai {LoginRules.MaxFailedAttempts} lần liên tiếp.",
                NotificationTargets.Users,
                TargetRefId: user.UserCode,
                IsImportant: true), ct);

            logger.LogWarning("Tài khoản {UserCode} bị khóa do đăng nhập sai {Attempts} lần liên tiếp.", user.UserCode, user.FailedLoginCount);
        }

        await db.SaveChangesAsync(ct);
    }

    private bool VerifyPassword(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            // Băm rỗng hoặc hỏng trong DB: coi như không khớp, không để thành 500 cho người dùng.
            logger.LogError("Băm mật khẩu trong DB không đúng định dạng BCrypt.");
            return false;
        }
    }

    private static ApiException InvalidCredentials()
        => ApiException.Unauthorized(LoginRules.InvalidCredentialsMessage, ApiErrorCodes.InvalidCredentials);

    private static (string Identifier, string Password) Validate(LoginRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var identifier = request.Identifier?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        if (identifier.Length == 0)
            errors[nameof(LoginRequest.Identifier)] = ["Nhập email hoặc mã người dùng."];
        else if (identifier.Length > ValidationLimits.EmailMaxLength)
            errors[nameof(LoginRequest.Identifier)] = [$"Tối đa {ValidationLimits.EmailMaxLength} ký tự."];

        if (password.Length == 0)
            errors[nameof(LoginRequest.Password)] = ["Nhập mật khẩu."];
        else if (password.Length > LoginRules.PasswordMaxLength)
            errors[nameof(LoginRequest.Password)] = [$"Tối đa {LoginRules.PasswordMaxLength} ký tự."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (identifier, password);
    }
}
