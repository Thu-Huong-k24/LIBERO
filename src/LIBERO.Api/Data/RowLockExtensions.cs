using LIBERO.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Data;

/// <summary>
/// Khóa hàng bằng <c>SELECT … FOR UPDATE</c> (D-A1, BR-38, BR-39). Quy tắc toàn hệ thống để không deadlock:
/// <b>bản sao (BookCopyId tăng dần) → đơn/phiếu → đầu sách (BookId tăng dần)</b>. Mọi helper ở đây
/// luôn sắp id tăng dần và <c>ORDER BY</c> cùng khóa, nên hai giao dịch yêu cầu cùng tập hàng theo thứ tự khác nhau
/// vẫn khóa theo cùng một thứ tự.
/// <para>
/// Ràng buộc sử dụng: phải gọi trong transaction đang mở (<c>Database.BeginTransactionAsync</c>); ngoài transaction khóa
/// được nhả ngay khi câu lệnh kết thúc nên không bảo vệ gì, vì thế helper ném lỗi thay vì chạy im lặng. Thực thể đang được
/// EF theo dõi sẽ được nạp lại sau khi khóa để thấy giá trị mới nhất (người khác có thể đã commit trong lúc chờ khóa),
/// nên hãy khóa trước khi sửa: thay đổi chưa lưu trên thực thể đó bị bỏ.
/// </para>
/// </summary>
public static class RowLockExtensions
{
    /// <summary>Khóa các bản sao theo <c>book_copy_id</c> tăng dần. Id không tồn tại bị bỏ qua (kiểm số lượng ở nơi gọi).</summary>
    public static Task<IReadOnlyList<BookCopy>> LockBookCopiesAsync(
        this LiberoDbContext db, IEnumerable<long> bookCopyIds, CancellationToken ct = default)
    {
        var ids = SortedDistinct(bookCopyIds);
        return LockAsync(db, db.BookCopies.FromSql(
            $"SELECT * FROM book_copies WHERE book_copy_id = ANY({ids}) ORDER BY book_copy_id FOR UPDATE"), ct);
    }

    /// <summary>Khóa mọi bản sao của một đầu sách, theo <c>book_copy_id</c> tăng dần (đặt giữ chọn bản sao, BR-04).</summary>
    public static Task<IReadOnlyList<BookCopy>> LockCopiesOfBookAsync(
        this LiberoDbContext db, long bookId, CancellationToken ct = default) =>
        LockAsync(db, db.BookCopies.FromSql(
            $"SELECT * FROM book_copies WHERE book_id = {bookId} ORDER BY book_copy_id FOR UPDATE"), ct);

    /// <summary>Khóa các đầu sách theo <c>book_id</c> tăng dần. Luôn gọi <b>sau</b> khi đã khóa bản sao.</summary>
    public static Task<IReadOnlyList<Book>> LockBooksAsync(
        this LiberoDbContext db, IEnumerable<long> bookIds, CancellationToken ct = default)
    {
        var ids = SortedDistinct(bookIds);
        return LockAsync(db, db.Books.FromSql(
            $"SELECT * FROM books WHERE book_id = ANY({ids}) ORDER BY book_id FOR UPDATE"), ct);
    }

    /// <summary>Khóa một đơn đặt giữ và trả giá trị hiện tại; null nếu không tồn tại. Gọi sau khi đã khóa bản sao của đơn.</summary>
    public static async Task<Reservation?> LockReservationAsync(
        this LiberoDbContext db, long reservationId, CancellationToken ct = default) =>
        (await LockAsync(db, db.Reservations.FromSql(
            $"SELECT * FROM reservations WHERE reservation_id = {reservationId} FOR UPDATE"), ct)).SingleOrDefault();

    /// <summary>
    /// Khóa dòng độc giả bằng <c>FOR NO KEY UPDATE</c> (BR-01, BR-38): tuần tự hóa các phiếu mượn của <b>cùng một độc giả</b> để
    /// hạn mức không bị vượt khi hai phiếu mượn các bản sao khác nhau chạy đồng thời. Không dùng <c>FOR UPDATE</c> vì nó chặn
    /// cả việc chèn dòng tham chiếu độc giả (đơn đặt giữ, phiếu) của giao dịch khác. Trả <c>false</c> nếu không có độc giả đó.
    /// Là khóa đầu tiên của giao dịch mượn (trước khóa bản sao).
    /// </summary>
    public static async Task<bool> LockReaderRowAsync(
        this LiberoDbContext db, long userId, CancellationToken ct = default)
    {
        RequireTransaction(db);
        var rows = await db.Database
            .SqlQuery<long>($"SELECT user_id AS \"Value\" FROM users WHERE user_id = {userId} AND role = 'Reader' FOR NO KEY UPDATE")
            .ToListAsync(ct);
        return rows.Count > 0;
    }

    /// <summary>
    /// Khóa đơn đang mở (Pending/Confirmed) giữ một bản sao; null nếu không có. Tối đa một đơn mở mỗi bản sao
    /// (<c>uq_reservations_copy_active</c>). Gọi sau khi đã khóa bản sao.
    /// </summary>
    public static async Task<Reservation?> LockOpenReservationOfCopyAsync(
        this LiberoDbContext db, long bookCopyId, CancellationToken ct = default) =>
        (await LockAsync(db, db.Reservations.FromSql(
            $"SELECT * FROM reservations WHERE book_copy_id = {bookCopyId} AND status IN ('Pending', 'Confirmed') FOR UPDATE"), ct)).SingleOrDefault();

    /// <summary>Khóa một phiếu mượn và trả giá trị hiện tại; null nếu không tồn tại. Gọi sau khi đã khóa bản sao của phiếu.</summary>
    public static async Task<Loan?> LockLoanAsync(
        this LiberoDbContext db, long loanId, CancellationToken ct = default) =>
        (await LockAsync(db, db.Loans.FromSql(
            $"SELECT * FROM loans WHERE loan_id = {loanId} FOR UPDATE"), ct)).SingleOrDefault();

    /// <summary>Khóa một khoản phạt và trả giá trị hiện tại; null nếu không tồn tại (BE-306, BR-38).</summary>
    public static async Task<Fine?> LockFineAsync(
        this LiberoDbContext db, long fineId, CancellationToken ct = default) =>
        (await LockAsync(db, db.Fines.FromSql(
            $"SELECT * FROM fines WHERE fine_id = {fineId} FOR UPDATE"), ct)).SingleOrDefault();

    /// <summary>
    /// Khóa một tài khoản và trả giá trị hiện tại; null nếu không tồn tại. Dùng cho đăng nhập (BR-28): các lần thử đồng thời
    /// vào cùng tài khoản được xếp hàng nên bộ đếm sai không mất cập nhật. Hàng <c>users</c> không nằm trong chuỗi khóa
    /// bản sao → đơn/phiếu → sách nên không tạo vòng chờ với các thao tác lưu thông.
    /// </summary>
    public static async Task<User?> LockUserAsync(
        this LiberoDbContext db, long userId, CancellationToken ct = default) =>
        (await LockAsync(db, db.Users.FromSql(
            $"SELECT * FROM users WHERE user_id = {userId} FOR UPDATE"), ct)).SingleOrDefault();

    private static long[] SortedDistinct(IEnumerable<long> ids) =>
        ids.Distinct().Order().ToArray();

    private static void RequireTransaction(LiberoDbContext db)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "SELECT … FOR UPDATE chỉ có tác dụng trong transaction: gọi Database.BeginTransactionAsync trước khi khóa hàng.");
        }
    }

    private static async Task<IReadOnlyList<T>> LockAsync<T>(
        LiberoDbContext db, IQueryable<T> query, CancellationToken ct) where T : class
    {
        RequireTransaction(db);

        var alreadyTracked = db.ChangeTracker.Entries<T>()
            .Where(e => e.State is EntityState.Unchanged or EntityState.Modified)
            .Select(e => e.Entity)
            .ToHashSet(ReferenceEqualityComparer.Instance);

        var rows = await query.ToListAsync(ct);

        // Truy vấn trả lại đúng thể hiện đang theo dõi với giá trị CŨ; nạp lại để có giá trị sau khi khóa.
        foreach (var row in rows)
        {
            if (alreadyTracked.Contains(row))
                await db.Entry(row).ReloadAsync(ct);
        }

        return rows;
    }
}
