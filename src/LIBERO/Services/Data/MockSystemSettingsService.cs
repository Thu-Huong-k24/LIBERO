using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockSystemSettingsService : ISystemSettingsService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<ServiceResult<SystemSettings>> GetAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<SystemSettings>.Ok(MockDataSeed.Settings.Clone());
    }

    public async Task<ServiceResult> SaveBusinessAsync(SystemSettings settings, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var error = SystemSettingsRules.ValidateBusiness(settings);
        if (error != null)
        {
            return ServiceResult.Fail(error);
        }

        var current = MockDataSeed.Settings;
        var changes = new List<string>();
        void Diff<T>(string name, T before, T after)
        {
            if (!EqualityComparer<T>.Default.Equals(before, after))
            {
                changes.Add($"{name}: {before} → {after}");
            }
        }

        Diff("MaxBooks", current.MaxActiveLoans, settings.MaxActiveLoans);
        Diff("LoanDays", current.LoanDays, settings.LoanDays);
        Diff("FineRate", current.FinePerDay, settings.FinePerDay);
        Diff("ReserveHours", current.ReservationHoldHours, settings.ReservationHoldHours);

        if (changes.Count == 0)
        {
            return ServiceResult.Fail("Chưa có thay đổi nào để lưu.");
        }

        current.MaxActiveLoans = settings.MaxActiveLoans;
        current.LoanDays = settings.LoanDays;
        current.FinePerDay = settings.FinePerDay;
        current.ReservationHoldHours = settings.ReservationHoldHours;

        // BR-35: áp cho giao dịch mới; phiếu/đơn đã tạo giữ giá trị cũ (phiếu chụp FinePerDay lúc lập)
        LoanPolicy.Apply(current);
        MockDataSeed.Audit(AuditCategory.Config, "Đổi cấu hình", "Tham số nghiệp vụ", string.Join("; ", changes));
        return ServiceResult.Ok("Đã cập nhật cấu hình. Giá trị mới áp dụng cho giao dịch tiếp theo.");
    }

    public async Task<ServiceResult> SaveSmtpAsync(SystemSettings settings, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var error = SystemSettingsRules.ValidateSmtp(settings);
        if (error != null)
        {
            return ServiceResult.Fail(error);
        }

        var current = MockDataSeed.Settings;
        current.SmtpHost = settings.SmtpHost.Trim();
        current.SmtpPort = settings.SmtpPort;
        current.SmtpUser = settings.SmtpUser.Trim();
        current.SmtpUseSsl = settings.SmtpUseSsl;
        current.SmtpSenderName = settings.SmtpSenderName.Trim();
        if (!string.IsNullOrEmpty(settings.SmtpPassword) && settings.SmtpPassword != "********")
        {
            current.SmtpPassword = settings.SmtpPassword;
        }

        // Không ghi mật khẩu vào nhật ký
        MockDataSeed.Audit(AuditCategory.Config, "Đổi cấu hình", "SMTP", $"{current.SmtpHost}:{current.SmtpPort}, người gửi {current.SmtpUser}.");
        return ServiceResult.Ok("Đã lưu cấu hình SMTP.");
    }

    public async Task<ServiceResult> SendTestEmailAsync(SystemSettings settings, string recipient, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency * 3, cancellationToken);

        var error = SystemSettingsRules.ValidateSmtp(settings);
        if (error != null)
        {
            return ServiceResult.Fail(error);
        }

        if (!FormValidation.IsValidEmail(recipient))
        {
            return ServiceResult.Fail("Email nhận thử không hợp lệ.");
        }

        MockDataSeed.Audit(AuditCategory.Config, "Gửi email thử", "SMTP", $"Mô phỏng gửi tới {recipient.Trim()} qua {settings.SmtpHost}:{settings.SmtpPort}.");
        return ServiceResult.Ok($"Đã mô phỏng gửi email thử tới {recipient.Trim()} (chưa gửi thật khi chưa có backend).");
    }
}
