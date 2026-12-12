namespace LIBERO.Api.Auditing;

/// <summary>
/// Tên hành động ghi vào Audit Log (BR-36): khóa/mở khóa tài khoản, đổi vai trò, đổi cấu hình, thu phạt, nhập kho, import/export.
/// Chuỗi tiếng Việt vì màn Audit Log hiển thị nguyên văn; giữ đúng các nhãn mà prototype/WPF đang dùng.
/// Hành động mới phải thêm vào đây, không viết chuỗi rời ở nơi gọi.
/// </summary>
public static class AuditActions
{
    // Tài khoản
    public const string AccountCreated = "Tạo tài khoản";
    public const string AccountUpdated = "Sửa tài khoản";
    public const string AccountLocked = "Khóa tài khoản";
    public const string AccountUnlocked = "Mở khóa tài khoản";
    public const string RoleChanged = "Đổi vai trò";
    public const string ProfileUpdated = "Cập nhật hồ sơ";

    // Bảo mật
    public const string PasswordChanged = "Đổi mật khẩu";
    public const string PasswordChangeFailed = "Đổi mật khẩu thất bại";
    public const string PasswordReset = "Đặt lại mật khẩu";

    // Cấu hình
    public const string ConfigChanged = "Đổi cấu hình";
    public const string SmtpTestSent = "Gửi email thử";

    // Mượn trả và đặt giữ
    public const string LoanCreated = "Lập phiếu mượn";
    public const string FineCollected = "Thu tiền phạt";
    public const string ReservationConfirmed = "Xác nhận đặt giữ";
    public const string ReservationRejected = "Từ chối đặt giữ";

    // Kho sách
    public const string BookCreated = "Thêm sách mới";
    public const string BookUpdated = "Sửa thông tin sách";
    public const string StockAdded = "Nhập thêm bản sao";
    public const string CopyUpdated = "Sửa bản sao";
    public const string BooksImported = "Import sách";
    public const string ReportExported = "Xuất báo cáo";
}
