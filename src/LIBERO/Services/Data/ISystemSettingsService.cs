using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Cấu hình hệ thống (BR-35, BR-37). Giá trị mới chỉ áp dụng cho giao dịch tạo SAU khi lưu.</summary>
public interface ISystemSettingsService
{
    /// <summary>Bản sao cấu hình hiện tại (sửa bản sao không ảnh hưởng hệ thống cho tới khi lưu).</summary>
    Task<ServiceResult<SystemSettings>> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Lưu bốn tham số nghiệp vụ: MaxBooks, LoanDays, FineRate, ReserveHours.</summary>
    Task<ServiceResult> SaveBusinessAsync(SystemSettings settings, CancellationToken cancellationToken = default);

    Task<ServiceResult> SaveSmtpAsync(SystemSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Mô phỏng gửi email thử: kiểm tra cấu hình rồi báo kết quả (chưa gửi thật khi chưa có backend).</summary>
    Task<ServiceResult> SendTestEmailAsync(SystemSettings settings, string recipient, CancellationToken cancellationToken = default);
}
