namespace LIBERO.Api.Auditing;

/// <summary>
/// Một dòng Audit Log cần ghi. <see cref="Details"/> là đối tượng được ghi thành JSON; quy ước khuyến nghị:
/// <c>{ before, after, note }</c> (giá trị trước/sau). <b>Không bao giờ</b> đưa mật khẩu, OTP, token hay secret SMTP vào đó:
/// <see cref="IAuditLogWriter"/> từ chối và ném <see cref="ArgumentException"/> (lỗi lập trình, không phải lỗi người dùng).
/// </summary>
/// <param name="Action">Một hằng của <see cref="AuditActions"/>.</param>
/// <param name="EntityType">Loại đối tượng, ví dụ "User", "Book", "Loan".</param>
/// <param name="EntityId">Mã đối tượng dạng chuỗi (UserCode, TX-xxxx, BookId…).</param>
/// <param name="ActorUserId">
/// Người thực hiện. Bỏ trống thì lấy người dùng của request hiện tại (JWT); không có request (job nền) thì là "hệ thống" (null).
/// Chỉ đặt tường minh khi người thực hiện khác người của request, ví dụ đăng nhập sai (chưa có JWT).
/// </param>
public sealed record AuditEntry(
    string Action,
    string? EntityType = null,
    string? EntityId = null,
    object? Details = null,
    int? ActorUserId = null);

/// <summary>
/// Ghi Audit Log (BR-36). Dòng log được thêm vào <b>cùng <c>DbContext</c></b> với giao dịch nghiệp vụ và chỉ được lưu khi
/// người gọi <c>SaveChanges</c> trong giao dịch đó: nghiệp vụ rollback thì log cũng mất, và không có log mồ côi cho thao tác không xảy ra.
/// Bảng <c>audit_logs</c> chỉ thêm, không sửa/xóa được (trigger ở DB).
/// </summary>
public interface IAuditLogWriter
{
    /// <exception cref="ArgumentException">Entry sai (Action rỗng/quá dài, Details chứa khóa nhạy cảm hoặc quá lớn).</exception>
    void Add(AuditEntry entry);
}
