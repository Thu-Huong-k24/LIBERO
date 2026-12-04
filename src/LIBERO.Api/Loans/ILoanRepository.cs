using LIBERO.Api.Domain;
using LIBERO.Api.Reservations;

namespace LIBERO.Api.Loans;

/// <summary>
/// Truy cập dữ liệu cho mượn sách. Bản thật (BE-302 phần DB) dùng EF Core + PostgreSQL và dùng chung bản ghi
/// <see cref="ReaderRecord"/>, <see cref="BookRecord"/>, <see cref="CopyRecord"/>, <see cref="ReservationRecord"/> với đặt giữ.
/// <para>
/// <b>Thứ tự khóa toàn hệ thống (BR-38, BR-39):</b> độc giả → bản sao (BookCopyId tăng dần) → đơn đặt giữ/phiếu →
/// đầu sách (BookId tăng dần). Thao tác khác không được khóa ngược thứ tự này.
/// </para>
/// </summary>
public interface ILoanRepository
{
    /// <summary>BR-38: một transaction; commit khi và chỉ khi kết quả thành công, vi phạm hoặc ngoại lệ thì rollback toàn bộ.</summary>
    Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken ct = default);

    /// <summary>Đọc thường (không khóa) theo mã thẻ (BR-26); null nếu không có.</summary>
    Task<ReaderRecord?> FindReaderByCodeAsync(string userCode, CancellationToken ct = default);

    /// <summary>
    /// Khóa dòng độc giả và trả giá trị <b>hiện tại</b>. Cần để hạn mức BR-01 đúng khi hai phiếu cho cùng một độc giả chạy
    /// đồng thời: khóa bản sao không chặn được hai phiếu mượn các bản <i>khác nhau</i> cùng vượt hạn mức.
    /// Bản DB dùng <c>FOR NO KEY UPDATE</c> (không <c>FOR UPDATE</c>) để không chặn giao dịch khác chèn dòng tham chiếu độc giả
    /// (đơn đặt giữ, phiếu). Khóa đầu tiên của giao dịch.
    /// </summary>
    Task<ReaderRecord?> LockReaderAsync(int userId, CancellationToken ct = default);

    /// <summary>Các phiếu chưa trả (Borrowed, Overdue) của độc giả. Gọi sau <see cref="LockReaderAsync"/>.</summary>
    Task<IReadOnlyList<LoanRecord>> GetOpenLoansAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> các bản sao, <b>sắp theo BookCopyId tăng dần</b> (BR-38); id không tồn tại bị bỏ qua
    /// (service so số lượng để báo 404).
    /// </summary>
    Task<IReadOnlyList<CopyRecord>> LockCopiesAsync(IReadOnlyCollection<int> bookCopyIds, CancellationToken ct = default);

    /// <summary>
    /// Khóa và trả giá trị hiện tại của đơn đang mở (Pending/Confirmed) giữ bản sao này; null nếu không có.
    /// Tối đa một đơn mở mỗi bản sao (ràng buộc <c>uq_reservations_copy_active</c>). Gọi sau khi đã khóa bản sao.
    /// </summary>
    Task<ReservationRecord?> LockOpenReservationOfCopyAsync(int bookCopyId, CancellationToken ct = default);

    /// <summary>Khóa các đầu sách, sắp theo BookId tăng dần; luôn sau khi đã khóa bản sao.</summary>
    Task<IReadOnlyList<BookRecord>> LockBooksAsync(IReadOnlyCollection<int> bookIds, CancellationToken ct = default);

    /// <summary>Số thứ tự kế tiếp cho mã TX-xxxx (DB: sequence, không rollback).</summary>
    Task<int> NextLoanNumberAsync(CancellationToken ct = default);

    /// <summary>
    /// Thêm phiếu. Bản DB phải đổi vi phạm <c>uq_loans_copy_active</c> (một phiếu mở mỗi bản sao) thành
    /// <c>CONCURRENCY_CONFLICT</c> thay vì để thành lỗi 500.
    /// </summary>
    Task AddLoanAsync(LoanRecord loan, CancellationToken ct = default);

    /// <summary>Ghi các thay đổi trên bản ghi đã nạp (bản sao, đầu sách, đơn).</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
