namespace LIBERO.Api.Notifications;

/// <summary>
/// Cấu hình SMTP cho <see cref="MailKitSmtpMailer"/> (BE-009 phần 1), đọc từ mục <c>Smtp</c> của cấu hình
/// (appsettings / biến môi trường <c>Smtp__Host</c> …). Dev dùng Mailpit: <c>localhost:1025</c>, không SSL.
/// BE-009 phần 2 sẽ đọc từ <c>system_configs</c> và giải mã App Password; mật khẩu không bao giờ commit vào appsettings.
/// </summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    /// <summary>Địa chỉ gửi; cũng là tên đăng nhập SMTP khi có <see cref="Password"/> (Gmail App Password).</summary>
    public string SenderEmail { get; set; } = string.Empty;

    public string SenderName { get; set; } = "Thư viện LIBERO";

    /// <summary>true: STARTTLS (cổng 465 thì SSL ngay khi kết nối). false: không mã hóa (chỉ dùng cho Mailpit dev).</summary>
    public bool EnableSsl { get; set; } = true;

    /// <summary>Trống: không xác thực (Mailpit). Đặt qua user-secrets hoặc biến môi trường, không commit.</summary>
    public string? Password { get; set; }

    public int TimeoutSeconds { get; set; } = 15;
}
