using System.ComponentModel.DataAnnotations;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LIBERO.Api.Auth;

/// <summary>
/// Tên biến môi trường và hằng số của Admin khởi tạo (D-A5, BE-007). Cấu hình đọc qua <see cref="IConfiguration"/> nên
/// biến môi trường <c>LIBERO_BOOTSTRAP_ADMIN_EMAIL</c> và <c>LIBERO_BOOTSTRAP_ADMIN_PASSWORD</c> (hoặc user-secrets cùng tên) đều dùng được.
/// </summary>
public static class BootstrapAdmin
{
    public const string EmailKey = "LIBERO_BOOTSTRAP_ADMIN_EMAIL";
    public const string PasswordKey = "LIBERO_BOOTSTRAP_ADMIN_PASSWORD";

    /// <summary>D-A5: mã người dùng cố định của Admin khởi tạo (tiền tố "AD" theo BR-33).</summary>
    public const string UserCode = "AD0001";

    public const string FullName = "Quản trị viên";
}

public enum BootstrapOutcome
{
    /// <summary>Không có biến cấu hình nào: không tạo gì (không có tài khoản mặc định).</summary>
    NotConfigured,

    /// <summary>Đã tạo Admin khởi tạo.</summary>
    Created,

    /// <summary>Đã có ít nhất một Admin: không tạo, không đổi gì (không ghi đè mật khẩu của Admin hiện có).</summary>
    AdminAlreadyExists
}

/// <summary>
/// Tạo Admin đầu tiên khi khởi động nếu đã đặt biến môi trường và hệ thống chưa có Admin nào (D-A5). Không đặt biến thì không
/// có tài khoản mặc định; mật khẩu không bao giờ được ghi log hay Audit. Cấu hình sai (chỉ đặt một biến, mật khẩu &lt; 8 ký tự,
/// email sai định dạng hoặc đã thuộc tài khoản khác) làm ứng dụng không khởi động, kèm thông báo nêu rõ lý do, thay vì lặng lẽ
/// bỏ qua và để hệ thống không có Admin.
/// </summary>
public sealed class AdminBootstrapper(
    LiberoDbContext db,
    IAuditLogWriter audit,
    TimeProvider time,
    ILogger<AdminBootstrapper> logger)
{
    public async Task<BootstrapOutcome> RunAsync(string? email, string? password, CancellationToken ct = default)
    {
        var hasEmail = !string.IsNullOrWhiteSpace(email);
        var hasPassword = !string.IsNullOrEmpty(password);
        if (!hasEmail && !hasPassword)
            return BootstrapOutcome.NotConfigured;

        if (hasEmail != hasPassword)
        {
            throw new InvalidOperationException(
                $"Phải đặt cả {BootstrapAdmin.EmailKey} và {BootstrapAdmin.PasswordKey}, hoặc không đặt biến nào.");
        }

        var normalizedEmail = Validate(email!, password!);

        if (await AdminExistsAsync(ct))
        {
            logger.LogInformation("Đã có tài khoản Admin; bỏ qua {EmailKey}/{PasswordKey}.", BootstrapAdmin.EmailKey, BootstrapAdmin.PasswordKey);
            return BootstrapOutcome.AdminAlreadyExists;
        }

        if (await db.Users.AnyAsync(u => u.Email == normalizedEmail, ct))
        {
            throw new InvalidOperationException(
                $"{BootstrapAdmin.EmailKey} trùng email của một tài khoản không phải Admin. Chọn email khác hoặc nâng quyền tài khoản đó bằng tay.");
        }

        var now = time.GetUtcNow();
        db.Users.Add(new User
        {
            UserCode = BootstrapAdmin.UserCode,
            FullName = BootstrapAdmin.FullName,
            Email = normalizedEmail,
            PasswordHash = PasswordHashing.Hash(password!),
            Role = UserRole.Admin,
            Status = UserStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        });

        // BR-36: người thực hiện là "hệ thống" (không có request), nên ActorUserId để trống.
        audit.Add(new AuditEntry(
            AuditActions.AccountCreated,
            EntityType: "User",
            EntityId: BootstrapAdmin.UserCode,
            Details: new
            {
                after = new { role = UserRole.Admin.ToString(), status = UserStatus.Active.ToString() },
                note = "Admin khởi tạo từ biến môi trường (D-A5)."
            }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Hai bản API khởi động cùng lúc: bản kia đã tạo AD0001. Chỉ chấp nhận nếu thật sự đã có Admin.
            db.ChangeTracker.Clear();
            if (await AdminExistsAsync(ct))
                return BootstrapOutcome.AdminAlreadyExists;

            throw new InvalidOperationException(
                $"Không tạo được Admin khởi tạo: mã {BootstrapAdmin.UserCode} hoặc email đã thuộc một tài khoản không phải Admin.", ex);
        }

        logger.LogInformation("Đã tạo Admin khởi tạo {UserCode}.", BootstrapAdmin.UserCode);
        return BootstrapOutcome.Created;
    }

    private Task<bool> AdminExistsAsync(CancellationToken ct) => db.Users.AnyAsync(u => u.Role == UserRole.Admin, ct);

    private static string Validate(string email, string password)
    {
        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > ValidationLimits.EmailMaxLength || !new EmailAddressAttribute().IsValid(normalized))
            throw new InvalidOperationException($"{BootstrapAdmin.EmailKey} không phải email hợp lệ (tối đa {ValidationLimits.EmailMaxLength} ký tự).");

        if (password.Length < ValidationLimits.PasswordMinLength)
            throw new InvalidOperationException($"{BootstrapAdmin.PasswordKey} phải có ít nhất {ValidationLimits.PasswordMinLength} ký tự.");

        if (password.Length > ProfileRules.PasswordMaxLength)
            throw new InvalidOperationException($"{BootstrapAdmin.PasswordKey} dài tối đa {ProfileRules.PasswordMaxLength} ký tự.");

        return normalized;
    }
}

public static class AdminBootstrapExtensions
{
    /// <summary>
    /// Chạy một lần lúc khởi động, sau khi DB đã sẵn sàng. Không đặt biến cấu hình thì <b>không chạm DB</b>
    /// (host test không có DB vẫn khởi động được).
    /// </summary>
    public static async Task BootstrapLiberoAdminAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var email = configuration[BootstrapAdmin.EmailKey];
        var password = configuration[BootstrapAdmin.PasswordKey];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrEmpty(password))
            return;

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AdminBootstrapper>().RunAsync(email, password, ct);
    }
}
