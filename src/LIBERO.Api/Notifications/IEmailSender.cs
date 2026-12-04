using System.Net.Mail;

namespace LIBERO.Api.Notifications;

/// <param name="To">Địa chỉ người nhận.</param>
/// <param name="UserId">Người nhận trong hệ thống (nếu có), để truy vết; không dùng để tìm địa chỉ.</param>
/// <param name="DedupeKey">
/// Khóa chống gửi trùng cho job lặp (nhắc hạn trả, đơn sắp hết hạn), ví dụ <c>loan-due:TX-2401:2026-12-10</c>.
/// Cùng khóa đã được xếp hàng thì lần sau bị bỏ qua. Để trống với email không lặp.
/// </param>
public sealed record EmailMessage(string To, string Subject, string Body, int? UserId = null, string? DedupeKey = null)
{
    internal const int MaxAddress = 255;
    internal const int MaxSubject = 200;
    internal const int MaxDedupeKey = 100;

    /// <exception cref="ArgumentException">Email sai: lỗi lập trình ở nơi gọi.</exception>
    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(To) || To.Length > MaxAddress || !MailAddress.TryCreate(To, out var parsed) || parsed.Address != To.Trim())
            throw new ArgumentException("Địa chỉ người nhận không hợp lệ.", nameof(To));
        if (string.IsNullOrWhiteSpace(Subject) || Subject.Length > MaxSubject || Subject.Contains('\r') || Subject.Contains('\n'))
            throw new ArgumentException($"Subject bắt buộc, một dòng, tối đa {MaxSubject} ký tự.", nameof(Subject));
        if (string.IsNullOrWhiteSpace(Body))
            throw new ArgumentException("Body là bắt buộc.", nameof(Body));
        if (DedupeKey is { Length: 0 or > MaxDedupeKey })
            throw new ArgumentException($"DedupeKey nếu có phải từ 1 đến {MaxDedupeKey} ký tự.", nameof(DedupeKey));
        if (UserId is <= 0)
            throw new ArgumentException("UserId phải là số dương.", nameof(UserId));
    }
}

/// <summary>
/// Gửi email nghiệp vụ (BR-11). Đây là hàng đợi, <b>không</b> gửi đồng bộ và không bao giờ làm hỏng giao dịch nghiệp vụ vì lỗi SMTP (D-29):
/// giao dịch chỉ xếp email vào hàng đợi, việc gửi và thử lại do worker làm sau commit (BE-009).
/// Bản mặc định hiện tại là <see cref="LoggingEmailSender"/> (chỉ ghi log, không gửi); <see cref="OutboxEmailSender"/> ghi vào bảng
/// <c>email_outbox</c> và sẽ thành bản mặc định khi worker có mặt.
/// </summary>
public interface IEmailSender
{
    /// <summary>Xếp email vào hàng đợi. Trả <c>false</c> nếu <see cref="EmailMessage.DedupeKey"/> đã có (email bị bỏ qua vì trùng).</summary>
    /// <exception cref="ArgumentException">Email sai.</exception>
    Task<bool> QueueAsync(EmailMessage message, CancellationToken ct = default);
}
