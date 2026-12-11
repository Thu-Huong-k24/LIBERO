using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Contracts.Auth;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Accounts;

public interface IForgotPasswordService
{
    /// <summary>
    /// UC-03, FR-AUTH-07, BR-31 (CONTRACT_MAPPING #3): sinh OTP 6 chữ số, băm và lưu hạn 5 phút,
    /// vô hiệu hóa OTP cũ chưa dùng và xếp email OTP vào hàng đợi outbox trong cùng transaction.
    /// Email sai định dạng → 400; email không tồn tại → 404.
    /// </summary>
    Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default);
}

public sealed class ForgotPasswordService(
    LiberoDbContext db,
    IEmailSender email,
    TimeProvider time,
    IHttpContextAccessor accessor) : IForgotPasswordService
{
    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var emailAddress = Validate(request);

        var userId = await db.Users.AsNoTracking()
            .Where(u => u.Email == emailAddress)
            .Select(u => (long?)u.UserId)
            .FirstOrDefaultAsync(ct);

        if (userId is null)
            throw ApiException.NotFound(PasswordResetRules.EmailNotFoundMessage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Khóa dòng user để tuần tự hóa các yêu cầu phát OTP đồng thời, tránh đụng uq_otp_user_outstanding.
        // Theo D-34, không kiểm Status == Locked ở đây để tránh lộ trạng thái khóa tài khoản qua endpoint công khai.
        var user = await db.LockUserAsync(userId.Value, ct)
            ?? throw ApiException.NotFound(PasswordResetRules.EmailNotFoundMessage);

        var now = time.GetUtcNow();

        var outstanding = await db.PasswordResetOtps
            .Where(o => o.UserId == user.UserId && o.ConsumedAt == null)
            .ToListAsync(ct);
        if (outstanding.Count > 0)
        {
            foreach (var old in outstanding)
                old.ConsumedAt = now;
            await db.SaveChangesAsync(ct); // đẩy UPDATE trước INSERT để thỏa partial unique index uq_otp_user_outstanding
        }

        var otp = PasswordResetRules.GenerateOtp();
        db.PasswordResetOtps.Add(new PasswordResetOtp
        {
            UserId = user.UserId,
            OtpHash = PasswordResetRules.HashOtp(otp),
            CreatedAt = now,
            ExpiresAt = now.Add(PasswordResetRules.OtpTtl),
            Attempts = 0,
            ConsumedAt = null,
            RequestedIp = accessor.HttpContext?.Connection.RemoteIpAddress
        });

        await email.QueueAsync(PasswordResetRules.BuildOtpEmail(user, otp), ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static string Validate(ForgotPasswordRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var email = AccountRules.ValidateEmail(request.Email, nameof(ForgotPasswordRequest.Email), errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
        return email!;
    }
}
