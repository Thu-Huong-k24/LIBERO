using LIBERO.Api.Auditing;
using LIBERO.Api.Security;
using LIBERO.Api.Data;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Contracts.Common;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Admin;

public interface ISmtpTestService
{
    /// <summary>CONTRACT_MAPPING #44, D-15: gửi email thử tới Admin đang đăng nhập bằng cấu hình <b>đã lưu</b>.</summary>
    /// <exception cref="ApiException">502 <c>SMTP_TEST_FAILED</c> (UC-15 [E2]).</exception>
    Task SendTestEmailAsync(CancellationToken ct = default);
}

/// <summary>
/// BE-107: gửi email thử ngay qua SMTP (không qua outbox, vì Admin cần kết quả ngay) và ghi Audit "Gửi email thử" (BR-36).
/// Tách khỏi <see cref="SystemConfigService"/> (đọc/ghi cấu hình) vì đây là thao tác gửi thư, khác trách nhiệm.
/// </summary>
public sealed class SmtpTestService(
    LiberoDbContext db,
    ISmtpSettingsProvider smtpSettings,
    ISmtpMailer mailer,
    IAuditLogWriter audit,
    ICurrentUser currentUser) : ISmtpTestService
{
    public const string TestEmailSubject = "Email thử từ hệ thống LIBERO";
    public const string SmtpTestFailedPrefix = "Gửi email thử thất bại: ";

    public async Task SendTestEmailAsync(CancellationToken ct = default)
    {
        var adminId = (long)currentUser.UserId;
        var recipient = await db.Users.AsNoTracking().Where(u => u.UserId == adminId).Select(u => u.Email).FirstOrDefaultAsync(ct)
                        ?? throw ApiException.Unauthorized();

        string? failure = null;
        try
        {
            var settings = await smtpSettings.GetAsync(ct);
            await mailer.SendAsync(settings, new EmailMessage(recipient, TestEmailSubject,
                "Đây là email thử do Quản trị viên gửi từ màn Cấu hình hệ thống của LIBERO.\n" +
                "Nhận được email này nghĩa là cấu hình SMTP đã lưu hoạt động đúng.",
                UserId: currentUser.UserId), ct);
        }
        catch (SmtpDeliveryException ex)
        {
            failure = ex.Message;
        }
        catch (ArgumentException)
        {
            failure = "Email của tài khoản Admin không hợp lệ.";
        }

        audit.Add(new AuditEntry(AuditActions.SmtpTestSent, "SystemConfig", "Smtp", new
        {
            result = failure is null ? "Thành công" : "Thất bại",
            note = failure
        }));
        await db.SaveChangesAsync(ct);

        if (failure is not null)
            throw ApiException.BadGateway(ApiErrorCodes.SmtpTestFailed, SmtpTestFailedPrefix + failure);
    }
}
