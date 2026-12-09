using LIBERO.Contracts.Admin;
using LIBERO.Models;
using LIBERO.Services.Data;

namespace LIBERO.Services.Api;

/// <summary>
/// BE-106 (nối UI): màn Cấu hình hệ thống đọc cấu hình thật qua <c>GET /api/admin/config</c> (CONTRACT_MAPPING #42, UC-15).
/// Bật bằng cờ <c>Api:UseConfig</c>; tắt cờ thì dùng <see cref="MockSystemSettingsService"/>.
/// <para>
/// Ghi cấu hình (<c>PUT /api/admin/config</c>, #43) và gửi email thử (#44) là BE-107/FE-501 (Ngày 9), chưa có endpoint, nên ba thao tác
/// ghi trả lỗi rõ ràng mà không gọi mạng. Không chuyển sang ghi vào mock: người dùng sẽ tưởng đã lưu lên server.
/// </para>
/// <para>
/// API không bao giờ trả App Password (NFR-05), chỉ <c>IsAppPasswordSet</c>; adapter đặt <see cref="SystemSettings.SmtpPassword"/> thành
/// <see cref="PasswordPlaceholder"/> (đã đặt) hoặc chuỗi rỗng (chưa đặt) để ViewModel hiện ô mật khẩu đã che như trước.
/// Các trường không có trong hợp đồng (số ngày/lượt gia hạn, phí xử lý, giờ mở cửa, tên người gửi) là hằng số nghiệp vụ, giữ mặc định của
/// <see cref="SystemSettings"/>.
/// </para>
/// </summary>
public sealed class ApiSystemSettingsService(ApiClient api) : ISystemSettingsService
{
    public const string Path = "api/admin/config";

    /// <summary>Giá trị giữ chỗ, không phải mật khẩu thật.</summary>
    public const string PasswordPlaceholder = "********";

    public const string WriteNotAvailableMessage =
        "Máy chủ chưa hỗ trợ lưu cấu hình (BE-107). Tắt cờ Api:UseConfig để dùng dữ liệu mẫu, hoặc đợi bản cập nhật kế tiếp.";

    public const string InvalidResponseMessage = "Máy chủ trả về cấu hình không hợp lệ. Vui lòng thử lại.";

    public async Task<ServiceResult<SystemSettings>> GetAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<SystemConfigDto>(Path, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<SystemSettings>();

        return result.Value is { Business: not null, Smtp: not null } dto
            ? ServiceResult<SystemSettings>.Ok(Map(dto))
            : ServiceResult<SystemSettings>.Fail(InvalidResponseMessage);
    }

    public Task<ServiceResult> SaveBusinessAsync(SystemSettings settings, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult.Fail(WriteNotAvailableMessage));

    public Task<ServiceResult> SaveSmtpAsync(SystemSettings settings, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult.Fail(WriteNotAvailableMessage));

    public Task<ServiceResult> SendTestEmailAsync(SystemSettings settings, string recipient, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult.Fail(WriteNotAvailableMessage));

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
}
