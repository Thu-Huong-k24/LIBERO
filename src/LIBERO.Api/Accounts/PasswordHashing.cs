namespace LIBERO.Api.Accounts;

/// <summary>
/// Băm và kiểm mật khẩu bằng BCrypt (BR-27, NFR-05). Chỉ có một nơi quy định work factor để mọi chỗ tạo băm mới
/// (đổi mật khẩu, bootstrap Admin, về sau là đăng ký và đặt lại mật khẩu) dùng chung một cấu hình.
/// </summary>
public static class PasswordHashing
{
    /// <summary>SRS 07 (NFR-05): BCrypt work factor 12.</summary>
    public const int WorkFactor = 12;

    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    /// <summary>
    /// Kiểm mật khẩu với băm lưu trong DB. Băm rỗng hoặc hỏng định dạng (BCrypt ném <see cref="BCrypt.Net.SaltParseException"/>
    /// hoặc <see cref="ArgumentException"/>) được coi là không khớp, để không thành lỗi 500; người gọi tự ghi log nếu cần.
    /// </summary>
    public static bool TryVerify(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            return false;
        }
    }
}
