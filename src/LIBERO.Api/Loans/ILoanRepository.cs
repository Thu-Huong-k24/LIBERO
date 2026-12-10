using LIBERO.Api.Persistence;

namespace LIBERO.Api.Loans;

/// <summary>
/// Truy cập dữ liệu cho mượn sách. Bản thật (BE-302 phần DB) dùng EF Core + PostgreSQL và dùng chung bản ghi
/// <see cref="ReaderRecord"/>, <see cref="BookRecord"/>, <see cref="CopyRecord"/>, <see cref="ReservationRecord"/> với đặt giữ.
/// <para>
/// <b>Thứ tự khóa toàn hệ thống (BR-38, BR-39):</b> độc giả → bản sao (BookCopyId tăng dần) → đơn đặt giữ/phiếu →
/// đầu sách (BookId tăng dần). Thao tác khác không được khóa ngược thứ tự này.
/// </para>
/// </summary>
public interface ILoanRepository : IUnitOfWork
{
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
    /// Thêm phiếu. Bản DB phải đổi vi phạm <c>uq_loans_active_copy</c> (một phiếu mở mỗi bản sao) thành
    /// <c>CONCURRENCY_CONFLICT</c> thay vì để thành lỗi 500.
    /// </summary>
    Task AddLoanAsync(LoanRecord loan, CancellationToken ct = default);

    /// <summary>Đọc thường đầu sách (không khóa). Dùng để xem trước giá sách khi quét trả (BE-303).</summary>
    Task<BookRecord?> FindBookAsync(int bookId, CancellationToken ct = default);

    /// <summary>Tìm phiếu đang mở (Borrowed/Overdue) theo barcode bản sao (BE-303, UC-11).</summary>
    Task<LoanRecord?> FindOpenLoanByBarcodeAsync(string barcode, CancellationToken ct = default);

    /// <summary>Đọc thường (không khóa) phiếu mượn để biết <c>BookCopyId</c> cần khóa trước.</summary>
    Task<LoanRecord?> FindLoanAsync(int loanId, CancellationToken ct = default);

    /// <summary>Khóa dòng phiếu mượn và trả giá trị hiện tại; gọi sau khi đã khóa bản sao của phiếu (BR-38).</summary>
    Task<LoanRecord?> LockLoanAsync(int loanId, CancellationToken ct = default);

    /// <summary>Thêm khoản phạt phát sinh khi trả sách (BR-05, BR-06).</summary>
    Task AddFineAsync(FineRecord fine, CancellationToken ct = default);

    /// <summary>Khóa dòng khoản phạt và trả giá trị hiện tại; null nếu không tồn tại (BE-306, BR-38).</summary>
    Task<FineRecord?> LockFineAsync(int fineId, CancellationToken ct = default);

    /// <summary>Kiểm tra đầu sách có đơn đặt giữ còn hiệu lực (Pending/Confirmed và chưa quá hạn) của độc giả khác không (BR-03).</summary>
    Task<bool> HasActiveReservationByOthersAsync(int bookId, int readerId, DateTimeOffset now, CancellationToken ct = default);
}
