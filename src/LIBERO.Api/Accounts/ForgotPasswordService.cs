using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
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

    /// <summary>
    /// UC-03, FR-AUTH-07, BR-31, D-11 (CONTRACT_MAPPING #4): xác thực OTP 6 chữ số theo email (hạn 5 phút, tối đa 4 lần sai).
    /// Sai ở lần thứ 5 thì vô hiệu hóa OTP ngay. OTP hợp lệ ở bước này KHÔNG tiêu thụ OTP để bước #5 dùng lại một lần.
    /// </summary>
    Task VerifyOtpAsync(VerifyOtpRequest request, CancellationToken ct = default);

    /// <summary>
    /// UC-03, FR-AUTH-07, BR-31, BR-36, D-11 (CONTRACT_MAPPING #5): kiểm lại OTP, tiêu thụ OTP một lần,
    /// cập nhật mật khẩu mới băm BCrypt và ghi Audit Log trong cùng transaction.
    /// </summary>
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
}

public sealed class ForgotPasswordService(
    LiberoDbContext db,
    IEmailSender email,
    TimeProvider time,
    IHttpContextAccessor accessor,
    IAuditLogWriter audit) : IForgotPasswordService
{
    private static readonly string DummyOtpHash = PasswordResetRules.HashOtp("000000");

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var emailAddress = ValidateEmailOnly(request);

        var userId = await FindUserIdByEmailAsync(emailAddress, ct);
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

    public Task VerifyOtpAsync(VerifyOtpRequest request, CancellationToken ct = default)
    {
        var (emailAddress, otp) = ValidateVerify(request);
        return ProcessOtpAttemptAsync(emailAddress, otp, newPassword: null, ct);
    }

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var (emailAddress, otp, newPassword) = ValidateReset(request);
        return ProcessOtpAttemptAsync(emailAddress, otp, newPassword, ct);
    }

    private async Task ProcessOtpAttemptAsync(string emailAddress, string candidateOtp, string? newPassword, CancellationToken ct)
    {
        var userId = await FindUserIdByEmailAsync(emailAddress, ct);
        if (userId is null)
        {
            PasswordResetRules.VerifyOtpHash(candidateOtp, DummyOtpHash);
            throw PasswordResetRules.InvalidOtp();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Khóa dòng user để tuần tự hóa các lần nhập OTP/đổi mật khẩu đồng thời (BR-31).
        var user = await db.LockUserAsync(userId.Value, ct);
        if (user is null)
        {
            PasswordResetRules.VerifyOtpHash(candidateOtp, DummyOtpHash);
            throw PasswordResetRules.InvalidOtp();
        }

        var otpRow = await db.PasswordResetOtps
            .Where(o => o.UserId == user.UserId && o.ConsumedAt == null)
            .OrderByDescending(o => o.OtpId)
            .FirstOrDefaultAsync(ct);
        if (otpRow is null)
        {
            PasswordResetRules.VerifyOtpHash(candidateOtp, DummyOtpHash);
            throw PasswordResetRules.InvalidOtp();
        }

        var now = time.GetUtcNow();
        var outcome = PasswordResetRules.EvaluateAttempt(otpRow, candidateOtp, now);

        switch (outcome)
        {
            case OtpAttemptOutcome.WrongOtp:
            case OtpAttemptOutcome.InvalidatedByAttempts:
                // Ghi nhận số lần sai (và ConsumedAt ở lần sai thứ 5) ngay cả khi trả lỗi 400.
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                throw PasswordResetRules.InvalidOtp();

            case OtpAttemptOutcome.ExpiredOrConsumed:
                throw PasswordResetRules.InvalidOtp();

            case OtpAttemptOutcome.Valid:
                if (newPassword is null)
                    return; // bước #4: OTP hợp lệ, giữ nguyên chưa tiêu thụ để bước #5 kiểm lại và tiêu thụ một lần

                otpRow.ConsumedAt = now;
                user.PasswordHash = PasswordHashing.Hash(newPassword);
                user.UpdatedAt = now; // bảng users không có trigger cập nhật updated_at
                audit.Add(new AuditEntry(
                    AuditActions.PasswordReset,
                    EntityType: "User",
                    EntityId: user.UserCode,
                    Details: new { note = "Người dùng đặt lại mật khẩu qua OTP." },
                    ActorUserId: IdConversion.ToContract(user.UserId)));

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return;

            default:
                throw new InvalidOperationException($"Trạng thái kiểm tra OTP không xác định: {outcome}");
        }
    }

    private Task<long?> FindUserIdByEmailAsync(string normalizedEmail, CancellationToken ct)
        => db.Users.AsNoTracking()
            .Where(u => u.Email == normalizedEmail)
            .Select(u => (long?)u.UserId)
            .FirstOrDefaultAsync(ct);

    private static string ValidateEmailOnly(ForgotPasswordRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var email = AccountRules.ValidateEmail(request.Email, nameof(ForgotPasswordRequest.Email), errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
        return email!;
    }

    private static (string Email, string Otp) ValidateVerify(VerifyOtpRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var email = AccountRules.ValidateEmail(request.Email, nameof(VerifyOtpRequest.Email), errors);
        var otp = PasswordResetRules.ValidateOtpFormat(request.Otp, nameof(VerifyOtpRequest.Otp), errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
        return (email!, otp!);
    }

    private static (string Email, string Otp, string NewPassword) ValidateReset(ResetPasswordRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var email = AccountRules.ValidateEmail(request.Email, nameof(ResetPasswordRequest.Email), errors);
        var otp = PasswordResetRules.ValidateOtpFormat(request.Otp, nameof(ResetPasswordRequest.Otp), errors);
        var password = AccountRules.ValidatePassword(request.NewPassword, nameof(ResetPasswordRequest.NewPassword), errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
        return (email!, otp!, password!);
    }
}
