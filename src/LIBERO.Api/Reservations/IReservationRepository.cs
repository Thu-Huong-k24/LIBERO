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

    Task<ReservationRecord?> FindReservationAsync(int reservationId, CancellationToken ct = default);

    /// <summary>Đơn Pending/Confirmed có <c>ExpiresAt</c> sớm hơn <paramref name="now"/> (cho job hết hạn).</summary>
    Task<IReadOnlyList<ReservationRecord>> FindOpenExpiredAsync(DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Số thứ tự kế tiếp cho mã RS-xxxx (DB: sequence).</summary>
    Task<int> NextReservationNumberAsync(CancellationToken ct = default);

    Task AddReservationAsync(ReservationRecord reservation, CancellationToken ct = default);

    /// <summary>Ghi các thay đổi trên bản ghi đã nạp (bản sao, đầu sách, đơn).</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Nguồn tham số nghiệp vụ, đọc tại thời điểm giao dịch (BR-35: có hiệu lực ngay, không hồi tố).</summary>
public interface IBusinessParametersProvider
{
    Task<BusinessParameters> GetAsync(CancellationToken ct = default);
}
