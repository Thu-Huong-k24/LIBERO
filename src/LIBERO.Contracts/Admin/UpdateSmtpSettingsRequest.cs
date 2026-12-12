using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Admin;

/// <summary>Cập nhật cấu hình SMTP (BR-11, UC-15 bước 4–5). Server mã hóa App Password khi lưu (NFR-05).</summary>
public sealed class UpdateSmtpSettingsRequest
{
    [StringLength(ValidationLimits.SmtpServerMaxLength, MinimumLength = 1)]
    public required string Server { get; init; }

    [Range(1, 65535)]
    public required int Port { get; init; }

    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string SenderEmail { get; init; }

    public required bool EnableSsl { get; init; }

    /// <summary>App Password mới. null hoặc rỗng = giữ nguyên mật khẩu đã lưu (trừ khi <see cref="ClearAppPassword"/> = true). Chỉ dùng cho request này.</summary>
    public string? AppPassword { get; init; }

    /// <summary>true = xóa App Password đã lưu khỏi cấu hình (không dùng chung với <see cref="AppPassword"/> khác rỗng).</summary>
    public bool ClearAppPassword { get; init; }
}
