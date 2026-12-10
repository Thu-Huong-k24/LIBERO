using System.Net.Mail;

namespace LIBERO.Api.Domain;

/// <summary>
/// Một quy tắc duy nhất cho "địa chỉ email hợp lệ" (BR-26): không rỗng, tối đa <see cref="MaxLength"/> ký tự sau khi cắt khoảng trắng,
/// và <see cref="MailAddress"/> đọc được đúng nguyên chuỗi (không chấp nhận dạng <c>"Tên" &lt;a@b&gt;</c>).
/// Trước đây năm nơi (email outbox, đặt giữ, job nền, cấu hình SMTP, mailer) tự viết lại với giới hạn độ dài khác nhau.
/// </summary>
public static class EmailAddressRules
{
    /// <summary>Độ dài cột <c>email_outbox.to_address</c>.</summary>
    public const int MaxLength = 255;

    public static bool IsValid(string? email, int maxLength = MaxLength)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;
        var trimmed = email.Trim();
        return trimmed.Length <= maxLength
               && MailAddress.TryCreate(trimmed, out var parsed)
               && parsed.Address == trimmed;
    }
}
