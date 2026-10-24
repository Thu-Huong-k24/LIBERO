namespace LIBERO.Contracts.Admin;

/// <summary>
/// Cấu hình SMTP để đọc (UC-15 tab "Email SMTP"). KHÔNG chứa App Password (NFR-05): chỉ cho biết đã đặt hay chưa.
/// </summary>
public sealed class SmtpSettingsDto
{
    public required string Server { get; init; }

    public required int Port { get; init; }

    public required string SenderEmail { get; init; }

    public required bool EnableSsl { get; init; }

    /// <summary>true nếu đã lưu App Password; giá trị không bao giờ được trả về.</summary>
    public required bool IsAppPasswordSet { get; init; }
}
