namespace LIBERO.Contracts.Common;

/// <summary>
/// Hằng số ràng buộc dữ liệu, mỗi hằng truy được về tài liệu nguồn.
/// Độ dài lấy từ SDD §3.3 (bảng Users, Books, BookCopies, Categories, Authors).
/// </summary>
public static class ValidationLimits
{
    /// <summary>BR-27: mật khẩu tối thiểu 8 ký tự.</summary>
    public const int PasswordMinLength = 8;

    /// <summary>BR-31: OTP 6 chữ số.</summary>
    public const int OtpLength = 6;

    public const string OtpPattern = @"^\d{6}$";

    /// <summary>SDD Users.UserCode (mã thẻ, ví dụ "22520001", "NV0007", "AD0001").</summary>
    public const int UserCodeMaxLength = 20;

    public const int FullNameMaxLength = 100;
    public const int EmailMaxLength = 100;
    public const int PhoneMaxLength = 15;
    public const int IdentityNumberMaxLength = 20;
    public const int LockReasonMaxLength = 255;

    public const int IsbnMaxLength = 20;
    public const int BookTitleMaxLength = 200;
    public const int AuthorNameMaxLength = 100;
    public const int CategoryNameMaxLength = 100;
    public const int PublisherMaxLength = 100;
    public const int CallNumberMaxLength = 30;
    public const int ShelfLocationMaxLength = 50;
    public const int BarcodeMaxLength = 50;
    public const int CopyNotesMaxLength = 500;

    /// <summary>BR-24: nhận xét bắt buộc, tối đa 1.000 ký tự.</summary>
    public const int ReviewCommentMaxLength = 1000;

    /// <summary>BR-24, DR-05: số sao từ 1 đến 5.</summary>
    public const int RatingMin = 1;
    public const int RatingMax = 5;

    /// <summary>BR-22: ảnh bìa JPG/PNG/WEBP, tối đa 5 MB (chưa có endpoint upload — xem traceability).</summary>
    public const long CoverImageMaxBytes = 5L * 1024 * 1024;

    /// <summary>BR-23: file import .xlsx/.xls/.csv, tối đa 10 MB.</summary>
    public const long ImportFileMaxBytes = 10L * 1024 * 1024;

    /// <summary>SDD SystemConfigs: ConfigValue VARCHAR(255); Notifications.Title/Message.</summary>
    public const int SmtpServerMaxLength = 255;
    public const int NotificationTitleMaxLength = 150;
    public const int NotificationMessageMaxLength = 500;
}
