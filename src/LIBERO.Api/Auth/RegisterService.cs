using System.ComponentModel.DataAnnotations;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LIBERO.Api.Auth;

/// <summary>Thông báo và kiểm tra đầu vào dùng chung cho đăng ký (BE-102) và Admin tạo tài khoản (BE-105).</summary>
public static class AccountRules
{
    public const string DuplicateEmailMessage = ProfileRules.DuplicateEmailMessage;
    public const string DuplicateIdentityNumberMessage = "Số CCCD/thẻ sinh viên này đã được đăng ký cho một tài khoản khác.";

    internal const string EmailConstraint = "uq_users_email";
    internal const string IdentityNumberConstraint = "uq_users_identity_number";

    /// <summary>BR-26: email lưu chữ thường. Trả null và ghi lỗi vào <paramref name="errors"/> khi sai.</summary>
    internal static string? ValidateEmail(string? raw, string field, Dictionary<string, string[]> errors)
    {
        var email = raw?.Trim().ToLowerInvariant() ?? string.Empty;
        if (email.Length == 0)
        {
            errors[field] = ["Nhập email."];
            return null;
        }

        if (email.Length > ValidationLimits.EmailMaxLength)
        {
            errors[field] = [$"Tối đa {ValidationLimits.EmailMaxLength} ký tự."];
            return null;
        }

        if (!new EmailAddressAttribute().IsValid(email))
        {
            errors[field] = ["Email không đúng định dạng."];
            return null;
        }

        return email;
    }

    internal static string? ValidateFullName(string? raw, string field, Dictionary<string, string[]> errors)
    {
        var fullName = raw?.Trim() ?? string.Empty;
        if (fullName.Length == 0)
        {
            errors[field] = ["Nhập họ tên."];
            return null;
        }

        if (fullName.Length > ValidationLimits.FullNameMaxLength)
        {
            errors[field] = [$"Tối đa {ValidationLimits.FullNameMaxLength} ký tự."];
            return null;
        }

        return fullName;
    }

    /// <summary>BR-27: mật khẩu từ 8 ký tự; giới hạn trên chặn đầu vào quá lớn trước khi băm.</summary>
    internal static string? ValidatePassword(string? raw, string field, Dictionary<string, string[]> errors)
    {
        var password = raw ?? string.Empty;
        if (password.Length < ValidationLimits.PasswordMinLength)
        {
            errors[field] = [$"Mật khẩu tối thiểu {ValidationLimits.PasswordMinLength} ký tự."];
            return null;
        }

        if (password.Length > ProfileRules.PasswordMaxLength)
        {
            errors[field] = [$"Tối đa {ProfileRules.PasswordMaxLength} ký tự."];
            return null;
        }

        return password;
    }

    internal static bool IsUniqueViolation(DbUpdateException ex, string constraint)
        => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
            && string.Equals(pg.ConstraintName, constraint, StringComparison.Ordinal);

    internal static ApiException DuplicateEmail()
        => ApiException.Conflict(ApiErrorCodes.DuplicateEmail, DuplicateEmailMessage);

    internal static ApiException DuplicateIdentityNumber()
        => ApiException.Conflict(ApiErrorCodes.DuplicateIdentityNumber, DuplicateIdentityNumberMessage);
}

public interface IRegisterService
{
    /// <summary>
    /// UC-02, FR-AUTH-06 (CONTRACT_MAPPING #2). Tạo tài khoản Độc giả, trạng thái Active; mã người dùng do server sinh (BR-26, D-15).
    /// Email hoặc IdentityNumber đã có → 409 <c>DUPLICATE_EMAIL</c> / <c>DUPLICATE_IDENTITY_NUMBER</c>; dữ liệu sai → 400 kèm <c>FieldErrors</c>.
    /// </summary>
    Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
}

public sealed class RegisterService(
    LiberoDbContext db,
    IUserCodeGenerator codes,
    TimeProvider time,
    IAuditLogWriter audit) : IRegisterService
{
    public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var (fullName, email, phone, identityNumber, password) = Validate(request);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Khóa tư vấn theo tiền tố nằm trong NextAsync nên hai đăng ký đồng thời được xếp hàng ở đây.
        var userCode = await codes.NextAsync(UserRole.Reader, ct);

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw AccountRules.DuplicateEmail();
        if (await db.Users.AnyAsync(u => u.IdentityNumber == identityNumber, ct))
            throw AccountRules.DuplicateIdentityNumber();

        var now = time.GetUtcNow();
        var user = new User
        {
            UserCode = userCode,
            FullName = fullName,
            Email = email,
            Phone = phone,
            IdentityNumber = identityNumber,
            PasswordHash = PasswordHashing.Hash(password),
            Role = UserRole.Reader,
            Status = UserStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex, AccountRules.EmailConstraint))
        {
            throw AccountRules.DuplicateEmail();
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex, AccountRules.IdentityNumberConstraint))
        {
            throw AccountRules.DuplicateIdentityNumber();
        }

        // BR-36: chưa có JWT nên người thực hiện là chính tài khoản vừa tạo. Không ghi mật khẩu vào Details.
        audit.Add(new AuditEntry(
            AuditActions.AccountCreated,
            EntityType: "User",
            EntityId: user.UserCode,
            Details: new
            {
                after = new { role = UserRole.Reader.ToString(), status = UserStatus.Active.ToString() },
                note = "Độc giả tự đăng ký."
            },
            ActorUserId: IdConversion.ToContract(user.UserId)));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ProfileService.ToDto(user);
    }

    private static (string FullName, string Email, string? Phone, string IdentityNumber, string Password) Validate(RegisterRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var fullName = AccountRules.ValidateFullName(request.FullName, nameof(RegisterRequest.FullName), errors);
        var email = AccountRules.ValidateEmail(request.Email, nameof(RegisterRequest.Email), errors);
        var password = AccountRules.ValidatePassword(request.Password, nameof(RegisterRequest.Password), errors);

        string? phone = null;
        var rawPhone = request.Phone?.Replace(" ", string.Empty);
        if (!string.IsNullOrEmpty(rawPhone))
        {
            if (rawPhone.Length > ValidationLimits.PhoneMaxLength || !ProfileRules.PhonePattern().IsMatch(rawPhone))
                errors[nameof(RegisterRequest.Phone)] = [$"Số điện thoại gồm 9 đến {ValidationLimits.PhoneMaxLength} chữ số."];
            else
                phone = rawPhone;
        }

        var identityNumber = request.IdentityNumber?.Trim() ?? string.Empty;
        if (identityNumber.Length == 0)
            errors[nameof(RegisterRequest.IdentityNumber)] = ["Nhập số CCCD/thẻ sinh viên."];
        else if (identityNumber.Length > ValidationLimits.IdentityNumberMaxLength)
            errors[nameof(RegisterRequest.IdentityNumber)] = [$"Tối đa {ValidationLimits.IdentityNumberMaxLength} ký tự."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (fullName!, email!, phone, identityNumber, password!);
    }
}
