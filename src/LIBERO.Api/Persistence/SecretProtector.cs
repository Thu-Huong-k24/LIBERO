using System.Security.Cryptography;
using System.Text;

namespace LIBERO.Api.Persistence;

/// <summary>Mã hóa bí mật lưu trong DB, hiện chỉ có App Password SMTP (NFR-05, BE-009).</summary>
public interface ISecretProtector
{
    /// <param name="purpose">Gắn bản mã với mục đích (dữ liệu xác thực kèm theo): bản mã của mục đích này không giải được cho mục đích khác.</param>
    /// <exception cref="InvalidOperationException">Chưa cấu hình khóa mã hóa.</exception>
    string Protect(string plaintext, string purpose);

    /// <exception cref="InvalidOperationException">Chưa cấu hình khóa mã hóa.</exception>
    /// <exception cref="SecretUnprotectException">Bản mã hỏng, sai định dạng, sai mục đích hoặc mã bằng khóa khác.</exception>
    string Unprotect(string protectedValue, string purpose);
}

public sealed class SecretUnprotectException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// AES-256-GCM với khóa đối xứng từ cấu hình <c>DataEncryption:Key</c> (base64 của đúng 32 byte), đặt bằng user-secrets hoặc biến môi trường
/// <c>DataEncryption__Key</c>, không commit. Định dạng lưu: <c>v1:</c> + base64(nonce 12 byte | tag 16 byte | bản mã).
/// Khóa được đọc khi cần (không chặn khởi động), nên máy dev chưa đặt khóa vẫn chạy được mọi chức năng khác.
/// Đổi hoặc mất khóa thì App Password đã lưu không giải được: Admin nhập lại App Password.
/// </summary>
public sealed class AesGcmSecretProtector(IConfiguration configuration) : ISecretProtector
{
    public const string ConfigKey = "DataEncryption:Key";
    public const string MissingKeyMessage =
        "Chưa cấu hình khóa mã hóa DataEncryption:Key (base64 của 32 byte ngẫu nhiên). Đặt bằng user-secrets hoặc biến môi trường DataEncryption__Key.";

    private const string Prefix = "v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public string Protect(string plaintext, string purpose)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var key = Key();
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return Prefix + Convert.ToBase64String(output);
    }

    public string Unprotect(string protectedValue, string purpose)
    {
        var key = Key();
        byte[] data;
        try
        {
            if (protectedValue is null || !protectedValue.StartsWith(Prefix, StringComparison.Ordinal))
                throw new SecretUnprotectException("Bí mật đã lưu không đúng định dạng.");
            data = Convert.FromBase64String(protectedValue[Prefix.Length..]);
        }
        catch (FormatException ex)
        {
            throw new SecretUnprotectException("Bí mật đã lưu không đúng định dạng.", ex);
        }

        if (data.Length < NonceSize + TagSize)
            throw new SecretUnprotectException("Bí mật đã lưu không đúng định dạng.");

        var plain = new byte[data.Length - NonceSize - TagSize];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize + TagSize), data.AsSpan(NonceSize, TagSize), plain, Encoding.UTF8.GetBytes(purpose));
        }
        catch (CryptographicException ex)
        {
            throw new SecretUnprotectException("Không giải mã được bí mật đã lưu (khóa mã hóa đã đổi hoặc dữ liệu bị sửa).", ex);
        }

        return Encoding.UTF8.GetString(plain);
    }

    private byte[] Key()
    {
        var raw = configuration[ConfigKey];
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException(MissingKeyMessage);
        try
        {
            var key = Convert.FromBase64String(raw.Trim());
            return key.Length == 32 ? key : throw new InvalidOperationException(MissingKeyMessage);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(MissingKeyMessage);
        }
    }
}
