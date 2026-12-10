using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using LIBERO.Api.Security;

namespace LIBERO.Api.Accounts;

/// <summary>
/// Hồ sơ cá nhân và đổi mật khẩu của chính người đang đăng nhập (UC-18, FR-ACC-01/02). Danh tính luôn lấy từ JWT
/// (<see cref="ICurrentUser"/>), request không nhận <c>UserId</c> nên không có đường đọc/sửa hồ sơ người khác (BR-32).
/// </summary>
public interface IProfileService
{
    /// <summary>CONTRACT_MAPPING #6. Không có <c>PasswordHash</c> hay bộ đếm đăng nhập trong kết quả.</summary>
    Task<UserDto> GetAsync(CancellationToken ct = default);

    /// <summary>
    /// CONTRACT_MAPPING #7. Chỉ đổi họ tên, số điện thoại và (tùy chọn) email; không đổi Role, Status, IdentityNumber, UserCode.
    /// Email trùng tài khoản khác → 409 <c>DUPLICATE_EMAIL</c> (BR-26); dữ liệu sai → 400 kèm <c>FieldErrors</c>.
    /// </summary>
    Task<UserDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct = default);

    /// <summary>
    /// CONTRACT_MAPPING #8. Sai mật khẩu hiện tại → 409 <c>WRONG_CURRENT_PASSWORD</c> (và ghi Audit thất bại);
    /// mật khẩu mới &lt; 8 ký tự hoặc trùng mật khẩu hiện tại → 400 kèm <c>FieldErrors</c>.
    /// </summary>
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);
}

public static partial class ProfileRules
{
    /// <summary>Chặn đầu vào quá lớn trước khi băm BCrypt, cùng giới hạn với đăng nhập.</summary>
    public const int PasswordMaxLength = LoginRules.PasswordMaxLength;

    /// <summary>
    /// Số điện thoại: 9 đến 15 chữ số, bỏ khoảng trắng (cùng quy tắc <c>FormValidation.IsValidPhone</c> của WPF, mở rộng tới 15
    /// theo <c>UpdateProfileRequest</c>/SDD). SRS không quy định định dạng riêng nên đây là mặc định (xem D-35).
    /// </summary>
    [GeneratedRegex(@"^\d{9,15}$")]
    public static partial Regex PhonePattern();

    public const string WrongCurrentPasswordMessage = "Mật khẩu hiện tại không đúng.";
    public const string DuplicateEmailMessage = "Email này đã được dùng bởi một tài khoản khác.";
    // Không chứa cụm "hiện tại": màn Tài khoản của WPF đặt lỗi cạnh ô "mật khẩu hiện tại" khi thông báo có cụm đó.
    public const string SameAsCurrentMessage = "Mật khẩu mới phải khác mật khẩu cũ.";
}

public sealed class ProfileService(
    LiberoDbContext db,
    ICurrentUser currentUser,
    TimeProvider time,
    IAuditLogWriter audit) : IProfileService
{
    public async Task<UserDto> GetAsync(CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == currentUser.UserId, ct)
            ?? throw ApiException.Unauthorized();
        return ToDto(user);
    }

    public async Task<UserDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct = default)
    {
        var (fullName, email, phone) = ValidateProfile(request);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.LockUserAsync(currentUser.UserId, ct) ?? throw ApiException.Unauthorized();

        var newEmail = email ?? user.Email; // null = giữ nguyên
        var changed = new List<string>(3);
        var before = new Dictionary<string, string?>();
        var after = new Dictionary<string, string?>();

        if (user.FullName != fullName)
            Change("fullName", user.FullName, fullName);
        if (user.Email != newEmail)
            Change("email", user.Email, newEmail);
        if (user.Phone != phone)
            Change("phone", user.Phone, phone);

        if (changed.Count == 0)
            return ToDto(user); // không có gì đổi: không ghi DB, không tạo Audit

        if (user.Email != newEmail
            && await db.Users.AnyAsync(u => u.Email == newEmail && u.UserId != user.UserId, ct))
        {
            throw DuplicateEmail();
        }

        user.FullName = fullName;
        user.Email = newEmail;
        user.Phone = phone;
        user.UpdatedAt = time.GetUtcNow(); // bảng users không có trigger cập nhật updated_at

        audit.Add(new AuditEntry(
            AuditActions.ProfileUpdated,
            EntityType: "User",
            EntityId: user.UserCode,
            Details: new { before, after, note = "Người dùng tự cập nhật hồ sơ: " + string.Join(", ", changed) }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateEmail(ex))
        {
            // Hai người cùng đổi sang một email trong cùng lúc: kiểm tra ở trên chưa thấy, ràng buộc duy nhất của DB bắt được.
            throw DuplicateEmail();
        }

        await tx.CommitAsync(ct);
        return ToDto(user);

        void Change(string field, string? from, string? to)
        {
            changed.Add(field);
            before[field] = from;
            after[field] = to;
        }
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default)
    {
        var (current, next) = ValidatePassword(request);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.LockUserAsync(currentUser.UserId, ct) ?? throw ApiException.Unauthorized();

        if (!PasswordHashing.TryVerify(current, user.PasswordHash))
        {
            // Ghi nhận lần thử sai (không kèm mật khẩu) rồi commit dù trả lỗi, để Admin thấy được các lần dò mật khẩu.
            audit.Add(new AuditEntry(
                AuditActions.PasswordChangeFailed,
                EntityType: "User",
                EntityId: user.UserCode,
                Details: new { note = ProfileRules.WrongCurrentPasswordMessage }));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw ApiException.Conflict(ApiErrorCodes.WrongCurrentPassword, ProfileRules.WrongCurrentPasswordMessage);
        }

        user.PasswordHash = PasswordHashing.Hash(next);
        user.UpdatedAt = time.GetUtcNow();
        audit.Add(new AuditEntry(
            AuditActions.PasswordChanged,
            EntityType: "User",
            EntityId: user.UserCode,
            Details: new { note = "Người dùng tự đổi mật khẩu." }));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    internal static UserDto ToDto(User user) => new()
    {
        UserId = IdConversion.ToContract(user.UserId),
        UserCode = user.UserCode,
        FullName = user.FullName,
        Email = user.Email,
        Phone = user.Phone,
        IdentityNumber = user.IdentityNumber,
        Role = user.Role,
        Status = user.Status,
        CreatedAt = user.CreatedAt.ToUniversalTime()
    };

    private static (string FullName, string? Email, string? Phone) ValidateProfile(UpdateProfileRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (fullName.Length == 0)
            errors[nameof(UpdateProfileRequest.FullName)] = ["Nhập họ tên."];
        else if (fullName.Length > ValidationLimits.FullNameMaxLength)
            errors[nameof(UpdateProfileRequest.FullName)] = [$"Tối đa {ValidationLimits.FullNameMaxLength} ký tự."];

        // BR-26: email lưu chữ thường (CHECK ck_users_email_lower). null = giữ nguyên; chuỗi trắng là sai, không phải "giữ nguyên".
        string? email = null;
        if (request.Email is not null)
        {
            email = request.Email.Trim().ToLowerInvariant();
            if (email.Length == 0 || !new EmailAddressAttribute().IsValid(email))
            {
                errors[nameof(UpdateProfileRequest.Email)] = ["Email không đúng định dạng."];
                email = null;
            }
            else if (email.Length > ValidationLimits.EmailMaxLength)
            {
                errors[nameof(UpdateProfileRequest.Email)] = [$"Tối đa {ValidationLimits.EmailMaxLength} ký tự."];
                email = null;
            }
        }

        // Rỗng/trắng = xóa số điện thoại (cột cho phép NULL).
        string? phone = null;
        var rawPhone = request.Phone?.Replace(" ", string.Empty);
        if (!string.IsNullOrEmpty(rawPhone))
        {
            if (rawPhone.Length > ValidationLimits.PhoneMaxLength || !ProfileRules.PhonePattern().IsMatch(rawPhone))
                errors[nameof(UpdateProfileRequest.Phone)] = [$"Số điện thoại gồm 9 đến {ValidationLimits.PhoneMaxLength} chữ số."];
            else
                phone = rawPhone;
        }

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (fullName, email, phone);
    }

    private static (string Current, string Next) ValidatePassword(ChangePasswordRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var current = request.CurrentPassword ?? string.Empty;
        var next = request.NewPassword ?? string.Empty;

        if (current.Length == 0)
            errors[nameof(ChangePasswordRequest.CurrentPassword)] = ["Nhập mật khẩu hiện tại."];
        else if (current.Length > ProfileRules.PasswordMaxLength)
            errors[nameof(ChangePasswordRequest.CurrentPassword)] = [$"Tối đa {ProfileRules.PasswordMaxLength} ký tự."];

        if (next.Length < ValidationLimits.PasswordMinLength)
            errors[nameof(ChangePasswordRequest.NewPassword)] = [$"Mật khẩu mới tối thiểu {ValidationLimits.PasswordMinLength} ký tự."];
        else if (next.Length > ProfileRules.PasswordMaxLength)
            errors[nameof(ChangePasswordRequest.NewPassword)] = [$"Tối đa {ProfileRules.PasswordMaxLength} ký tự."];
        else if (next == current)
            errors[nameof(ChangePasswordRequest.NewPassword)] = [ProfileRules.SameAsCurrentMessage];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (current, next);
    }

    private static bool IsDuplicateEmail(DbUpdateException ex)
        => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "uq_users_email" };

    private static ApiException DuplicateEmail()
        => ApiException.Conflict(ApiErrorCodes.DuplicateEmail, ProfileRules.DuplicateEmailMessage);
}
