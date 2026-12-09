namespace LIBERO.Api.Admin;

/// <summary>
/// Khóa SMTP trong bảng <c>system_configs</c>, khớp <c>database/seed/0002_seed_reference_data.sql</c>.
/// Bốn tham số nghiệp vụ (MaxBooks, LoanDays, FineRate, ReserveHours) do <c>DbBusinessParametersProvider</c> đọc.
/// </summary>
public static class SystemConfigKeys
{
    public const string SmtpHost = "SmtpHost";
    public const string SmtpPort = "SmtpPort";
    public const string SmtpSenderEmail = "SmtpSenderEmail";
    public const string SmtpEnableSsl = "SmtpEnableSsl";

    /// <summary>App Password đã mã hóa (NFR-05). Không bao giờ trả ra response, chỉ suy ra <c>IsAppPasswordSet</c>.</summary>
    public const string SmtpPasswordEncrypted = "SmtpPasswordEncrypted";

    internal static readonly string[] Smtp = [SmtpHost, SmtpPort, SmtpSenderEmail, SmtpEnableSsl, SmtpPasswordEncrypted];
}
