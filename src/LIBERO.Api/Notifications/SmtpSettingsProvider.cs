using LIBERO.Api.Persistence;

namespace LIBERO.Api.Notifications;

/// <summary>Thiết lập SMTP hiện hành (BR-11: Admin cấu hình động). Đọc mỗi lần gọi, không cache, nên cấu hình mới có hiệu lực ngay.</summary>
public interface ISmtpSettingsProvider
{
    /// <exception cref="SmtpDeliveryException">
    /// App Password đã lưu nhưng không giải mã được (thiếu/đổi khóa <c>DataEncryption:Key</c>, dữ liệu hỏng); <c>IsConfigurationError = true</c>.
    /// </exception>
    Task<SmtpSettings> GetAsync(CancellationToken ct = default);
}

/// <summary>BE-009: đọc SMTP từ <c>system_configs</c> và giải mã App Password bằng <see cref="ISecretProtector"/> (NFR-05).</summary>
public sealed class DbSmtpSettingsProvider(SystemConfigStore store, ISecretProtector protector) : ISmtpSettingsProvider
{
    public const string PasswordPurpose = SystemConfigKeys.SmtpPasswordEncrypted;

    public const string CannotDecryptMessage =
        "Không giải mã được App Password SMTP đã lưu (khóa mã hóa của máy chủ đã đổi hoặc chưa đặt). Admin hãy nhập lại App Password.";

    public async Task<SmtpSettings> GetAsync(CancellationToken ct = default)
    {
        var stored = await store.ReadSmtpAsync(ct);
        string? password = null;
        if (stored.IsPasswordSet)
        {
            try
            {
                password = protector.Unprotect(stored.EncryptedPassword!, PasswordPurpose);
            }
            catch (Exception ex) when (ex is SecretUnprotectException or InvalidOperationException)
            {
                throw new SmtpDeliveryException(CannotDecryptMessage, ex) { IsConfigurationError = true };
            }
        }

        return new SmtpSettings
        {
            Host = stored.Host,
            Port = stored.Port,
            SenderEmail = stored.SenderEmail,
            EnableSsl = stored.EnableSsl,
            Password = password
        };
    }
}
