using LIBERO.Contracts.Admin;
using LIBERO.Models;
using LIBERO.Services.Data;

namespace LIBERO.Services.Api;

/// <summary>
/// Màn Cấu hình hệ thống của Admin qua API thật (UC-15): đọc <c>GET /api/admin/config</c> (#42, BE-106), lưu <c>PUT /api/admin/config</c>
/// (#43, BE-107) và gửi email thử <c>POST /api/admin/config/smtp-test</c> (#44, D-15). Bật bằng cờ <c>Api:UseConfig</c>; tắt cờ thì dùng
/// <see cref="MockSystemSettingsService"/>.
/// <para>
/// App Password (NFR-05, D-19): API không bao giờ trả mật khẩu, chỉ <c>IsAppPasswordSet</c>; adapter đặt <see cref="SystemSettings.SmtpPassword"/>
/// thành <see cref="PasswordPlaceholder"/> (đã đặt) hoặc rỗng. Khi lưu, ô còn là giá trị giữ chỗ hoặc rỗng nghĩa là giữ mật khẩu cũ (gửi
/// <c>AppPassword = null</c>).
/// </para>
/// <para>
/// Email thử (D-15): hợp đồng không nhận người nhận; server gửi tới email của Admin đang đăng nhập bằng cấu hình <b>đã lưu</b>.
/// Địa chỉ nhập ở ô "Gửi thử tới" và các thay đổi chưa lưu bị bỏ qua; thông báo thành công nói rõ điều này.
/// </para>
/// Các trường không có trong hợp đồng (số ngày/lượt gia hạn, phí xử lý, giờ mở cửa, tên người gửi) là hằng số nghiệp vụ, giữ mặc định.
/// </summary>
public sealed class ApiSystemSettingsService(ApiClient api) : ISystemSettingsService
{
    public const string Path = "api/admin/config";
    public const string SmtpTestPath = "api/admin/config/smtp-test";

    /// <summary>Giá trị giữ chỗ, không phải mật khẩu thật. Trùng <c>SystemConfigViewModel.PasswordMask</c>.</summary>
    public const string PasswordPlaceholder = "********";

    public const string InvalidResponseMessage = "Máy chủ trả về cấu hình không hợp lệ. Vui lòng thử lại.";
    public const string BusinessSavedMessage = "Đã cập nhật cấu hình. Giá trị mới áp dụng cho giao dịch tiếp theo.";
    public const string SmtpSavedMessage = "Đã lưu cấu hình SMTP.";
    public const string TestEmailSentMessage =
        "Đã gửi email thử tới email của tài khoản Admin đang đăng nhập, dùng cấu hình SMTP đã lưu. Hãy kiểm tra hộp thư.";

    public async Task<ServiceResult<SystemSettings>> GetAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<SystemConfigDto>(Path, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<SystemSettings>();

        return IsValid(result.Value)
            ? ServiceResult<SystemSettings>.Ok(Map(result.Value!))
            : ServiceResult<SystemSettings>.Fail(InvalidResponseMessage);
    }

    public async Task<ServiceResult> SaveBusinessAsync(SystemSettings settings, CancellationToken cancellationToken = default)
    {
        var request = new UpdateSystemConfigRequest { Business = ToBusinessRequest(settings) };
        return await PutAsync(request, BusinessSavedMessage, cancellationToken);
    }

    public async Task<ServiceResult> SaveSmtpAsync(SystemSettings settings, CancellationToken cancellationToken = default)
    {
        var request = new UpdateSystemConfigRequest { Smtp = ToSmtpRequest(settings) };
        return await PutAsync(request, SmtpSavedMessage, cancellationToken);
    }

    public async Task<ServiceResult> SendTestEmailAsync(SystemSettings settings, string recipient, CancellationToken cancellationToken = default)
    {
        var result = await api.PostAsync(SmtpTestPath, null, cancellationToken);
        return result.IsSuccess ? ServiceResult.Ok(TestEmailSentMessage) : WithFieldMessage(result.Failure!);
    }

    /// <summary>DTO của Contracts → model UI. Trường không có trong DTO giữ mặc định.</summary>
    public static SystemSettings Map(SystemConfigDto dto) => new()
    {
        MaxActiveLoans = dto.Business.MaxBooks,
        LoanDays = dto.Business.LoanDays,
        FinePerDay = dto.Business.FineRate,
        ReservationHoldHours = dto.Business.ReserveHours,
        SmtpHost = dto.Smtp.Server ?? string.Empty,
        SmtpPort = dto.Smtp.Port,
        SmtpUser = dto.Smtp.SenderEmail ?? string.Empty,
        SmtpUseSsl = dto.Smtp.EnableSsl,
        SmtpPassword = dto.Smtp.IsAppPasswordSet ? PasswordPlaceholder : string.Empty
    };

    public static UpdateBusinessParametersRequest ToBusinessRequest(SystemSettings s) => new()
    {
        MaxBooks = s.MaxActiveLoans,
        LoanDays = s.LoanDays,
        FineRate = s.FinePerDay,
        ReserveHours = s.ReservationHoldHours
    };

    /// <summary>Ô mật khẩu rỗng hoặc còn là giá trị giữ chỗ → <c>AppPassword = null</c> (giữ mật khẩu đã lưu), trừ khi <see cref="SystemSettings.ClearSmtpPassword"/> = true để xóa mật khẩu đã lưu.</summary>
    public static UpdateSmtpSettingsRequest ToSmtpRequest(SystemSettings s)
    {
        var clear = s.ClearSmtpPassword && string.IsNullOrWhiteSpace(s.SmtpPassword);
        return new UpdateSmtpSettingsRequest
        {
            Server = (s.SmtpHost ?? string.Empty).Trim(),
            Port = s.SmtpPort,
            SenderEmail = (s.SmtpUser ?? string.Empty).Trim(),
            EnableSsl = s.SmtpUseSsl,
            AppPassword = clear || string.IsNullOrWhiteSpace(s.SmtpPassword) || s.SmtpPassword == PasswordPlaceholder ? null : s.SmtpPassword,
            ClearAppPassword = clear
        };
    }

    private async Task<ServiceResult> PutAsync(UpdateSystemConfigRequest request, string successMessage, CancellationToken ct)
    {
        var result = await api.PutAsync<SystemConfigDto>(Path, request, ct);
        if (!result.IsSuccess)
            return WithFieldMessage(result.Failure!);
        return IsValid(result.Value) ? ServiceResult.Ok(successMessage) : ServiceResult.Fail(InvalidResponseMessage);
    }

    /// <summary>
    /// Màn Cấu hình hiện một dòng lỗi cho cả form: với 400 có <c>FieldErrors</c>, dùng thông báo của trường đầu tiên (vd. "Số sách mượn tối đa
    /// phải từ 1 đến 50.") thay cho câu chung "Dữ liệu không hợp lệ"; vẫn giữ <c>FieldErrors</c> cho nơi cần hiện cạnh ô nhập.
    /// </summary>
    private static ServiceResult WithFieldMessage(ApiFailure failure)
    {
        var first = failure.FieldErrors?.Values.SelectMany(v => v).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
        return first is null
            ? failure.ToServiceResult()
            : (failure with { Message = first }).ToServiceResult();
    }

    private static bool IsValid(SystemConfigDto? dto) => dto is { Business: not null, Smtp: not null };
}
