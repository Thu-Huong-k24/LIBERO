using LIBERO.Api.Domain;

namespace LIBERO.Api.Reservations;

/// <summary>
/// Truy cập dữ liệu cho đặt giữ. Bản thật (BE-301 phần DB) dùng EF Core + PostgreSQL; bản giả trong test giữ dữ liệu
/// trong bộ nhớ nhưng tuân cùng hợp đồng khóa/transaction để logic được kiểm chứng trước khi có DB.
/// </summary>
public interface IReservationRepository
{
    /// <summary>
    /// BR-38: chạy <paramref name="work"/> trong một transaction. Commit khi và chỉ khi kết quả thành công;
    /// vi phạm quy tắc hoặc ngoại lệ → rollback toàn bộ (không cập nhật nửa chừng).
    /// </summary>
    Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken ct = default);

    Task<ReaderRecord?> FindReaderAsync(int userId, CancellationToken ct = default);

    /// <summary>Đọc thường (không khóa). Dùng để kiểm tồn trước khi khóa; xem <see cref="LockBookAsync"/>.</summary>
    Task<BookRecord?> FindBookAsync(int bookId, CancellationToken ct = default);

    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> mọi bản sao của đầu sách, <b>sắp theo BookCopyId tăng dần</b> (BR-38, BR-39).
    /// Phải gọi trước <see cref="LockBookAsync"/> để mọi giao dịch khóa cùng thứ tự, tránh deadlock.
    /// </summary>
    Task<IReadOnlyList<CopyRecord>> LockCopiesOfBookAsync(int bookId, CancellationToken ct = default);

    Task<CopyRecord?> LockCopyAsync(int bookCopyId, CancellationToken ct = default);

    /// <summary>Khóa dòng đầu sách để cập nhật <c>AvailableCopies</c>; luôn sau khi đã khóa các bản sao.</summary>
    Task<BookRecord?> LockBookAsync(int bookId, CancellationToken ct = default);

    /// <summary>Độc giả đã có đơn Pending/Confirmed cho đầu sách này chưa (BR-15).</summary>
    Task<bool> HasOpenReservationAsync(int readerId, int bookId, CancellationToken ct = default);

    /// <summary>
    /// Đọc thường (không khóa), chỉ để biết đơn tồn tại, chủ đơn và <c>BookCopyId</c> cần khóa. <b>Không</b> dùng
    /// trạng thái của kết quả này để quyết định: phải khóa bản sao rồi đọc lại bằng <see cref="LockReservationAsync"/>.
    /// </summary>
    Task<ReservationRecord?> FindReservationAsync(int reservationId, CancellationToken ct = default);

    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> dòng đơn và trả giá trị <b>hiện tại</b> (bản DB phải nạp lại, không dùng bản đang
    /// được EF theo dõi). Thứ tự khóa toàn hệ thống: bản sao (BookCopyId tăng dần) → đơn → đầu sách (BookId tăng dần).
    /// Gọi sau khi đã khóa bản sao của đơn, rồi kiểm lại trạng thái: đơn có thể đã bị giao dịch khác hủy/hết hạn và
    /// bản sao đã được người khác giữ lại.
    /// </summary>
    Task<ReservationRecord?> LockReservationAsync(int reservationId, CancellationToken ct = default);

    /// <summary>
    /// Tối đa <paramref name="limit"/> đơn Pending/Confirmed có <c>ExpiresAt</c> sớm hơn <paramref name="now"/>, đọc không
    /// khóa (cho job hết hạn; trạng thái phải kiểm lại sau khi khóa bằng <see cref="LockReservationAsync"/>).
    /// </summary>
    Task<IReadOnlyList<ReservationRecord>> FindOpenExpiredAsync(DateTimeOffset now, int limit, CancellationToken ct = default);

    /// <summary>Số thứ tự kế tiếp cho mã RS-xxxx (DB: sequence).</summary>
    Task<int> NextReservationNumberAsync(CancellationToken ct = default);

    /// <summary>
    /// Thêm đơn mới. Bản DB phải đổi vi phạm unique <c>uq_reservations_user_book_active</c> (23505) thành
    /// <c>DUPLICATE_RESERVATION</c> và <c>uq_reservations_copy_active</c> thành <c>CONCURRENCY_CONFLICT</c>
    /// (trả <see cref="RuleViolation"/>, không để thành lỗi 500): kiểm tra đơn trùng ở service chạy trước khi khóa nên
    /// hai request đồng thời của cùng độc giả có thể cùng qua bước đó.
    /// </summary>
    Task AddReservationAsync(ReservationRecord reservation, CancellationToken ct = default);

    /// <summary>Ghi các thay đổi trên bản ghi đã nạp (bản sao, đầu sách, đơn).</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Nguồn tham số nghiệp vụ, đọc tại thời điểm giao dịch (BR-35: có hiệu lực ngay, không hồi tố).</summary>
public interface IBusinessParametersProvider
{
    Task<BusinessParameters> GetAsync(CancellationToken ct = default);
}
