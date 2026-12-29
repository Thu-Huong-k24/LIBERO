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

namespace LIBERO.Api.Accounts;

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

        var user = AccountRules.NewActiveUser(
            userCode, fullName, email, password, UserRole.Reader, time.GetUtcNow(), phone, identityNumber);
        await AccountRules.InsertUserAsync(db, user, ct);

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
        else if (!identityNumber.All(char.IsAsciiLetterOrDigit))
            errors[nameof(RegisterRequest.IdentityNumber)] = ["Số CCCD/thẻ sinh viên chỉ gồm chữ và số."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (fullName!, email!, phone, identityNumber, password!);
    }
}
