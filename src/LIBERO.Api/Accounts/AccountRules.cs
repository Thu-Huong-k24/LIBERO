using System.ComponentModel.DataAnnotations;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LIBERO.Api.Accounts;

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

        if (email.Contains("..", StringComparison.Ordinal) || !new EmailAddressAttribute().IsValid(email))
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

    /// <summary>Tài khoản mới ở trạng thái Active, mật khẩu băm BCrypt (BR-27). Dùng chung cho đăng ký, Admin tạo tài khoản và bootstrap Admin.</summary>
    internal static User NewActiveUser(
        string userCode, string fullName, string email, string password, UserRole role, DateTimeOffset now,
        string? phone = null, string? identityNumber = null) => new()
    {
        UserCode = userCode,
        FullName = fullName,
        Email = email,
        Phone = phone,
        IdentityNumber = identityNumber,
        PasswordHash = PasswordHashing.Hash(password),
        Role = role,
        Status = UserStatus.Active,
        CreatedAt = now,
        UpdatedAt = now
    };

    /// <summary>
    /// Lưu tài khoản mới; hai request đồng thời vượt qua bước kiểm tra trùng thì ràng buộc unique của DB quyết định → 409
    /// <c>DUPLICATE_EMAIL</c> / <c>DUPLICATE_IDENTITY_NUMBER</c>.
    /// </summary>
    internal static async Task InsertUserAsync(LiberoDbContext db, User user, CancellationToken ct)
    {
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, EmailConstraint))
        {
            throw DuplicateEmail();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, IdentityNumberConstraint))
        {
            throw DuplicateIdentityNumber();
        }
    }
}
