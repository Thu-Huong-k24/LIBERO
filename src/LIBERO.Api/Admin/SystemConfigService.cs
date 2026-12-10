using System.Net.Mail;
using LIBERO.Api.Auditing;
using LIBERO.Api.Auth;
using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Admin;

public interface ISystemConfigService
{
    /// <summary>CONTRACT_MAPPING #42, FR-CFG-01. Không bao giờ chứa App Password (NFR-05).</summary>
    Task<SystemConfigDto> GetAsync(CancellationToken ct = default);

    /// <summary>CONTRACT_MAPPING #43, FR-CFG-01/02, BR-35, BR-36. Trả cấu hình sau khi lưu.</summary>
    /// <exception cref="ApiException">400 kèm <c>FieldErrors</c> khi giá trị ngoài khoảng của SRS 4.6.</exception>
    Task<SystemConfigDto> UpdateAsync(UpdateSystemConfigRequest request, CancellationToken ct = default);

    /// <summary>CONTRACT_MAPPING #44, D-15: gửi email thử tới Admin đang đăng nhập bằng cấu hình <b>đã lưu</b>.</summary>
    /// <exception cref="ApiException">502 <c>SMTP_TEST_FAILED</c> (UC-15 [E2]).</exception>
    Task SendTestEmailAsync(CancellationToken ct = default);
}

/// <summary>
/// BE-106, BE-107: cấu hình hệ thống của Admin. Tham số nghiệp vụ đọc qua <see cref="IBusinessParametersProvider"/> (cùng nguồn với mượn/đặt
/// giữ, đọc mỗi giao dịch nên giá trị mới có hiệu lực cho giao dịch sau và không hồi tố, BR-35). SMTP đọc/ghi qua <see cref="SystemConfigStore"/>;
/// App Password mã hóa bằng <see cref="ISecretProtector"/> trước khi lưu và không bao giờ trả ra hay ghi vào Audit Log (NFR-05, D-19).
/// </summary>
public sealed class SystemConfigService(
    LiberoDbContext db,
    IBusinessParametersProvider parameters,
    SystemConfigStore store,
    ISecretProtector protector,
    ISmtpSettingsProvider smtpSettings,
    ISmtpMailer mailer,
    IAuditLogWriter audit,
    ICurrentUser currentUser) : ISystemConfigService
{
    // SRS 4.6: khoảng hợp lệ. FineRate: hợp đồng và ràng buộc DB yêu cầu > 0 (SRS ghi ≥ 0; theo thứ tự ưu tiên, hợp đồng thắng).
    public const int MaxBooksMax = 50;
    public const int LoanDaysMax = 90;
    public const int ReserveHoursMax = 168;
    public const int AppPasswordMaxLength = 256;

    public const string TestEmailSubject = "Email thử từ hệ thống LIBERO";
    public const string SmtpTestFailedPrefix = "Gửi email thử thất bại: ";

    public async Task<SystemConfigDto> GetAsync(CancellationToken ct = default)
    {
        var business = await parameters.GetAsync(ct);
        var smtp = await store.ReadSmtpAsync(ct);
        return ToDto(business, smtp);
    }

    public async Task<SystemConfigDto> UpdateAsync(UpdateSystemConfigRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();
        if (request.Business is { } b)
            ValidateBusiness(b, errors);
        if (request.Smtp is { } s)
            ValidateSmtp(s, errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await store.LockForWriteAsync(ct);
            var changes = new Dictionary<string, object>();

            if (request.Business is { } business)
                await ApplyBusinessAsync(business, changes, ct);
            if (request.Smtp is { } smtp)
                await ApplySmtpAsync(smtp, changes, ct);

            if (changes.Count > 0)
            {
                await store.UpsertAsync(changes, currentUser.UserId, ct);
                await db.SaveChangesAsync(ct); // Audit Log cùng transaction (BR-36).
            }

            await tx.CommitAsync(ct);
        }

        return await GetAsync(ct);
    }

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

    private async Task ApplyBusinessAsync(UpdateBusinessParametersRequest request, Dictionary<string, object> changes, CancellationToken ct)
    {
        var before = await parameters.GetAsync(ct);
        var after = new BusinessParameters
        {
            MaxBooks = request.MaxBooks,
            LoanDays = request.LoanDays,
            FineRate = request.FineRate,
            ReserveHours = request.ReserveHours
        };

        if (before.MaxBooks != after.MaxBooks) changes[SystemConfigKeys.MaxBooks] = after.MaxBooks;
        if (before.LoanDays != after.LoanDays) changes[SystemConfigKeys.LoanDays] = after.LoanDays;
        if (before.FineRate != after.FineRate) changes[SystemConfigKeys.FineRate] = after.FineRate;
        if (before.ReserveHours != after.ReserveHours) changes[SystemConfigKeys.ReserveHours] = after.ReserveHours;

        if (before == after)
            return;

        audit.Add(new AuditEntry(AuditActions.ConfigChanged, "SystemConfig", "Business", new
        {
            before = new { before.MaxBooks, before.LoanDays, before.FineRate, before.ReserveHours },
            after = new { after.MaxBooks, after.LoanDays, after.FineRate, after.ReserveHours },
            note = "Tham số nghiệp vụ; áp dụng cho giao dịch tạo sau thời điểm lưu (BR-35)."
        }));
    }

    private async Task ApplySmtpAsync(UpdateSmtpSettingsRequest request, Dictionary<string, object> changes, CancellationToken ct)
    {
        var before = await store.ReadSmtpAsync(ct);
        var server = request.Server.Trim();
        var sender = request.SenderEmail.Trim();
        var replacePassword = !string.IsNullOrWhiteSpace(request.AppPassword);

        if (before.Host != server) changes[SystemConfigKeys.SmtpHost] = server;
        if (before.Port != request.Port) changes[SystemConfigKeys.SmtpPort] = request.Port;
        if (before.SenderEmail != sender) changes[SystemConfigKeys.SmtpSenderEmail] = sender;
        if (before.EnableSsl != request.EnableSsl) changes[SystemConfigKeys.SmtpEnableSsl] = request.EnableSsl;
        if (replacePassword)
            changes[SystemConfigKeys.SmtpPasswordEncrypted] = protector.Protect(request.AppPassword!, DbSmtpSettingsProvider.PasswordPurpose);

        var fieldsChanged = before.Host != server || before.Port != request.Port || before.SenderEmail != sender || before.EnableSsl != request.EnableSsl;
        if (!fieldsChanged && !replacePassword)
            return;

        // D-19: không bao giờ ghi App Password (kể cả bản mã) vào Audit Log; chỉ ghi chú là đã thay.
        audit.Add(new AuditEntry(AuditActions.ConfigChanged, "SystemConfig", "Smtp", new
        {
            before = new { server = before.Host, port = before.Port, senderEmail = before.SenderEmail, enableSsl = before.EnableSsl },
            after = new { server, port = request.Port, senderEmail = sender, enableSsl = request.EnableSsl },
            note = replacePassword ? "Cấu hình SMTP; đã thay App Password." : "Cấu hình SMTP; giữ nguyên App Password."
        }));
    }

    private static void ValidateBusiness(UpdateBusinessParametersRequest b, Dictionary<string, string[]> errors)
    {
        if (b.MaxBooks is < 1 or > MaxBooksMax)
            errors["Business.MaxBooks"] = [$"Số sách mượn tối đa phải từ 1 đến {MaxBooksMax}."];
        if (b.LoanDays is < 1 or > LoanDaysMax)
            errors["Business.LoanDays"] = [$"Số ngày mượn phải từ 1 đến {LoanDaysMax}."];
        if (b.FineRate <= 0)
            errors["Business.FineRate"] = ["Đơn giá phạt phải là số dương."];
        if (b.ReserveHours is < 1 or > ReserveHoursMax)
            errors["Business.ReserveHours"] = [$"Giờ giữ chỗ phải từ 1 đến {ReserveHoursMax}."];
    }

    private static void ValidateSmtp(UpdateSmtpSettingsRequest s, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(s.Server) || s.Server.Trim().Any(char.IsWhiteSpace) || s.Server.Trim().Length > ValidationLimits.SmtpServerMaxLength)
            errors["Smtp.Server"] = ["Nhập máy chủ SMTP hợp lệ (không chứa khoảng trắng)."];
        if (s.Port is < 1 or > 65535)
            errors["Smtp.Port"] = ["Cổng SMTP phải từ 1 đến 65535."];
        var sender = s.SenderEmail?.Trim() ?? string.Empty;
        if (sender.Length == 0 || sender.Length > ValidationLimits.EmailMaxLength
            || !MailAddress.TryCreate(sender, out var parsed) || parsed.Address != sender)
            errors["Smtp.SenderEmail"] = ["Email gửi không hợp lệ."];
        if (s.AppPassword is { Length: > AppPasswordMaxLength })
            errors["Smtp.AppPassword"] = [$"App Password tối đa {AppPasswordMaxLength} ký tự."];
    }

    private static SystemConfigDto ToDto(BusinessParameters business, StoredSmtpConfig smtp) => new()
    {
        Business = new BusinessParametersDto
        {
            MaxBooks = business.MaxBooks,
            LoanDays = business.LoanDays,
            FineRate = business.FineRate,
            ReserveHours = business.ReserveHours
        },
        Smtp = new SmtpSettingsDto
        {
            Server = smtp.Host,
            Port = smtp.Port,
            SenderEmail = smtp.SenderEmail,
            EnableSsl = smtp.EnableSsl,
            // Chỉ cho biết đã lưu hay chưa; giá trị (kể cả bản mã hóa) không rời khỏi server.
            IsAppPasswordSet = smtp.IsPasswordSet
        }
    };
}
