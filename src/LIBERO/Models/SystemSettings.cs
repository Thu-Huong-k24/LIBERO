namespace LIBERO.Models;

/// <summary>Cấu hình thư viện (BR-35 / BR-37) và cấu hình email SMTP. Thay đổi chỉ áp dụng cho giao dịch tạo SAU khi lưu.</summary>
public sealed class SystemSettings
{
    public int MaxActiveLoans { get; set; } = 5;
    public int LoanDays { get; set; } = 14;
    public int RenewDays { get; set; } = 7;
    public int MaxRenewals { get; set; } = 1;
    public int ReservationHoldHours { get; set; } = 72;
    public decimal FinePerDay { get; set; } = 5000;
    public decimal ProcessingFee { get; set; } = 20000;

    /// <summary>BR-37: giờ mở cửa.</summary>
    public string OpeningHours { get; set; } = "Thứ 2 - Thứ 6: 07:30 - 20:00 · Thứ 7: 08:00 - 17:00";

    public bool SmtpEnabled { get; set; } = true;
    public string SmtpHost { get; set; } = "smtp.library.edu.vn";
    public int SmtpPort { get; set; } = 587;
    public bool SmtpUseSsl { get; set; } = true;
    public string SmtpUser { get; set; } = "no-reply@library.edu.vn";
    public string SmtpPassword { get; set; } = "********";
    public bool ClearSmtpPassword { get; set; }
    public string SmtpSenderName { get; set; } = "Thư viện LIBERO";

    public SystemSettings Clone() => (SystemSettings)MemberwiseClone();
}

/// <summary>
/// Khoảng giá trị hợp lệ của tham số cấu hình (BR-35: chỉ bốn tham số MaxBooks, LoanDays, FineRate, ReserveHours cấu hình được).
/// Khoảng cụ thể là giả định giao diện (xem BUSINESS_DECISIONS.md D-26), không phải số liệu trong SRS.
/// </summary>
public static class SystemSettingsRules
{
    public const int MaxLoansMin = 1, MaxLoansMax = 20;
    public const int LoanDaysMin = 1, LoanDaysMax = 60;
    public const decimal FineMin = 0, FineMax = 100000;
    public const int HoldHoursMin = 1, HoldHoursMax = 168;

    public static string? ValidateBusiness(SystemSettings s)
    {
        if (s.MaxActiveLoans is < MaxLoansMin or > MaxLoansMax) return $"Số sách mượn tối đa phải từ {MaxLoansMin} đến {MaxLoansMax}.";
        if (s.LoanDays is < LoanDaysMin or > LoanDaysMax) return $"Số ngày mượn phải từ {LoanDaysMin} đến {LoanDaysMax}.";
        if (s.FinePerDay < FineMin || s.FinePerDay > FineMax) return $"Đơn giá phạt phải từ {FineMin:N0} đến {FineMax:N0} ₫/ngày.";
        if (s.ReservationHoldHours is < HoldHoursMin or > HoldHoursMax) return $"Giờ giữ chỗ phải từ {HoldHoursMin} đến {HoldHoursMax}.";
        return null;
    }

    public static string? ValidateSmtp(SystemSettings s)
    {
        if (string.IsNullOrWhiteSpace(s.SmtpHost)) return "Nhập máy chủ SMTP.";
        if (s.SmtpPort is < 1 or > 65535) return "Cổng SMTP phải từ 1 đến 65535.";
        if (string.IsNullOrWhiteSpace(s.SmtpUser) || !s.SmtpUser.Contains('@') || s.SmtpUser.Contains(' ')) return "Email gửi không hợp lệ.";
        return null;
    }
}
