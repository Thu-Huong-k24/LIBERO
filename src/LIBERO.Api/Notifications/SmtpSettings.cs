using LIBERO.Api.Persistence;

namespace LIBERO.Api.Notifications;

/// <summary>
/// Thiết lập cho một lần gửi SMTP (BE-009). Lấy từ <c>system_configs</c> qua <see cref="ISmtpSettingsProvider"/> (BR-11: Admin cấu hình động),
/// <see cref="Password"/> là App Password đã giải mã, chỉ sống trong bộ nhớ của lần gửi. Dev dùng Mailpit: Admin lưu máy chủ
/// <c>localhost</c>, cổng 1025, tắt SSL, không App Password.
/// </summary>
public sealed record SmtpSettings
{
    public string Host { get; init; } = string.Empty;

    public int Port { get; init; } = StoredSmtpConfig.DefaultPort;

    /// <summary>Địa chỉ gửi; cũng là tên đăng nhập SMTP khi có <see cref="Password"/> (Gmail App Password).</summary>
    public string SenderEmail { get; init; } = string.Empty;

    public string SenderName { get; init; } = "Thư viện LIBERO";

    /// <summary>true: STARTTLS (cổng 465 thì SSL ngay khi kết nối). false: không mã hóa (chỉ dùng cho Mailpit dev).</summary>
    public bool EnableSsl { get; init; } = true;

    /// <summary>Trống: không xác thực (Mailpit).</summary>
    public string? Password { get; init; }

    public int TimeoutSeconds { get; init; } = 15;

    /// <summary>Không in <see cref="Password"/> khi ghi log hay debug.</summary>
    public override string ToString() => $"SmtpSettings {{ Host = {Host}, Port = {Port}, SenderEmail = {SenderEmail}, EnableSsl = {EnableSsl}, Password = {(string.IsNullOrEmpty(Password) ? "(trống)" : "***")} }}";
}
