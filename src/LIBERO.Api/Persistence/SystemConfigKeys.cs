namespace LIBERO.Api.Persistence;

/// <summary>
/// Khóa trong bảng <c>system_configs</c>, khớp <c>database/seed/0002_seed_reference_data.sql</c>. Dùng chung cho Admin (đọc/ghi cấu hình)
/// và Notifications (gửi email) nên đặt ở Persistence (D-30).
/// </summary>
public static class SystemConfigKeys
{
    public const string MaxBooks = "MaxBooks";
    public const string LoanDays = "LoanDays";
    public const string FineRate = "FineRate";
    public const string ReserveHours = "ReserveHours";

    public const string SmtpHost = "SmtpHost";
    public const string SmtpPort = "SmtpPort";
    public const string SmtpSenderEmail = "SmtpSenderEmail";
    public const string SmtpEnableSsl = "SmtpEnableSsl";

    /// <summary>App Password đã mã hóa bằng <see cref="ISecretProtector"/> (NFR-05). Không bao giờ trả ra response hay ghi Audit Log.</summary>
    public const string SmtpPasswordEncrypted = "SmtpPasswordEncrypted";

    public const string OpenTime = "OpenTime";
    public const string CloseTime = "CloseTime";

    internal static readonly string[] Smtp = [SmtpHost, SmtpPort, SmtpSenderEmail, SmtpEnableSsl, SmtpPasswordEncrypted];
    internal static readonly string[] OpeningHours = [OpenTime, CloseTime];
}
