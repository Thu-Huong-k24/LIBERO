using LIBERO.Api.Domain;

namespace LIBERO.Api.Persistence;

/// <summary>
/// Đơn vị công việc chung của các repository lưu thông (BR-38). Mọi repository (<c>IReservationRepository</c>,
/// <c>ILoanRepository</c>, ...) kế thừa interface này; bản EF cài tất cả trên <b>cùng một</b> <c>DbContext</c> theo scope,
/// nên dịch vụ gọi nhiều repository trong một transaction (job hết hạn, trả sách) dùng chung một kết nối và một transaction.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// BR-38: chạy <paramref name="work"/> trong một transaction. Commit khi và chỉ khi kết quả thành công;
    /// vi phạm quy tắc hoặc ngoại lệ → rollback toàn bộ (không cập nhật nửa chừng).
    /// </summary>
    Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken ct = default);

    /// <summary>Ghi các thay đổi trên bản ghi đã nạp (bản sao, đầu sách, đơn, phiếu...).</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
