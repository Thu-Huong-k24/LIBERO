using LIBERO.Api.Persistence;
using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;

namespace LIBERO.Api.Loans;

/// <summary>
/// Logic mượn sách tại quầy (FR-DESK-01…03, BR-01, BR-02, BR-07, BR-09, BR-12, BR-13, BR-38) trên <see cref="ILoanRepository"/>.
/// Kết quả là <see cref="Result{T}"/>; tầng endpoint đổi <see cref="RuleViolation"/> sang <c>ApiException</c>.
/// Chưa gồm ghi Audit Log (BR-36) và chưa có endpoint (BE-302 phần DB).
/// </summary>
public sealed class LoanService(
    ILoanRepository repository,
    IBusinessParametersProvider parametersProvider,
    TimeProvider clock)
{
    /// <summary>Tình trạng của bản sao có thể cho mượn (D-05): Good hoặc MinorDamage.</summary>
    private static bool IsUsable(CopyRecord c) => c.Condition is CopyCondition.Good or CopyCondition.MinorDamage;

    // ===== Kiểm tra thẻ (GET /api/readers/{code}/eligibility, BR-12, D-04) =====

    /// <summary>
    /// "Kiểm tra thẻ": không đủ điều kiện → 409 kèm mã (D-04), kể cả tài khoản khóa. Chỉ đọc nên không mở transaction và
    /// không khóa; kết quả chỉ để hiển thị, <see cref="CreateAsync"/> kiểm lại dưới khóa (BR-12).
    /// </summary>
    public async Task<Result<BorrowerEligibility>> CheckEligibilityAsync(string userCode, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userCode);

        var parameters = await parametersProvider.GetAsync(ct);
        var now = clock.GetUtcNow();

        var reader = await repository.FindReaderByCodeAsync(userCode, ct);
        if (reader is null) return Violations.ReaderNotFound();

        var openLoans = await repository.GetOpenLoansAsync(reader.UserId, ct);
        var context = ContextOf(reader, openLoans, now);

        // requestedCount = 1: "còn mượn được ít nhất một cuốn" (xem BorrowEligibility.Check).
        var violation = BorrowEligibility.Check(context, parameters, requestedCount: 1);
        return violation is null
            ? new BorrowerEligibility(reader, context.ActiveLoanCount, parameters.MaxBooks)
            : violation;
    }

    // ===== Xác nhận mượn (POST /api/loans) =====

    /// <summary>
    /// Lập phiếu cho cả giỏ trong <b>một</b> transaction: hoặc mọi phiếu cùng được tạo, hoặc không phiếu nào (UC-10 [E6]).
    /// Thứ tự khóa: độc giả → bản sao (tăng dần) → đơn đặt giữ → đầu sách (tăng dần). Mọi kiểm tra chạy trước khi sửa bản ghi.
    /// Danh sách trả về theo đúng thứ tự <paramref name="bookCopyIds"/>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="bookCopyIds"/> rỗng hoặc trùng id, hoặc mã thẻ trống: lỗi dữ liệu vào, tầng endpoint phải chặn trước
    /// bằng 400 kèm <c>FieldErrors</c> (UC-10 [E5]).
    /// </exception>
    public Task<Result<IReadOnlyList<LoanRecord>>> CreateAsync(
        string userCode, IReadOnlyList<int> bookCopyIds, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userCode);
        ArgumentNullException.ThrowIfNull(bookCopyIds);
        if (bookCopyIds.Count == 0)
            throw new ArgumentException("Phiếu mượn không có bản sao nào.", nameof(bookCopyIds));
        if (bookCopyIds.Distinct().Count() != bookCopyIds.Count)
            throw new ArgumentException("Phiếu mượn có bản sao trùng.", nameof(bookCopyIds));

        return repository.InTransactionAsync<IReadOnlyList<LoanRecord>>(async () =>
        {
            var parameters = await parametersProvider.GetAsync(ct);

            // Đọc không khóa chỉ để biết độc giả nào cần khóa; mọi quyết định dựa trên bản đọc sau khi khóa.
            var peek = await repository.FindReaderByCodeAsync(userCode, ct);
            if (peek is null) return Violations.ReaderNotFound();

            var reader = await repository.LockReaderAsync(peek.UserId, ct);
            if (reader is null) return Violations.ReaderNotFound();

            // BR-07 điều kiện 2–5 và BR-01, theo thứ tự D-04, tính cho cả giỏ. Dưới khóa độc giả nên phiếu khác của
            // cùng độc giả vừa commit đã được tính.
            var openLoans = await repository.GetOpenLoansAsync(reader.UserId, ct);
            var violation = BorrowEligibility.Check(ContextOf(reader, openLoans, clock.GetUtcNow()), parameters, bookCopyIds.Count);
            if (violation is not null) return violation;

            // BR-38: khóa bản sao theo BookCopyId tăng dần dù giỏ được quét theo thứ tự nào.
            var copies = await repository.LockCopiesAsync(bookCopyIds, ct);
            if (copies.Count != bookCopyIds.Count) return Violations.CopyNotFound();

            // Đọc đồng hồ sau khi đã có khóa bản sao (đơn đặt giữ của bản đó chỉ đổi được khi giữ khóa này): chờ khóa có thể
            // lâu, hạn giữ, BorrowDate và DueDate phải tính theo lúc thật sự lập phiếu.
            var now = clock.GetUtcNow();

            // Đọc trạng thái sau khi khóa, quyết định cách mượn cho từng bản. Chưa sửa gì.
            var plans = new List<BorrowPlan>(copies.Count);
            foreach (var copy in copies.OrderBy(c => c.BookCopyId))
            {
                var plan = await PlanAsync(copy, reader.UserId, now, ct);
                if (!plan.IsSuccess) return plan.Violation!;
                plans.Add(plan.Value);
            }

            var books = (await repository.LockBooksAsync(plans.Select(p => p.Copy.BookId).Distinct().Order().ToList(), ct))
                .ToDictionary(b => b.BookId);

            foreach (var plan in plans)
            {
                // BR-21: đầu sách bị vô hiệu hóa không dùng được cho giao dịch mượn mới.
                if (!books.TryGetValue(plan.Copy.BookId, out var book) || !book.IsActive)
                    return Violations.BookNotFound();
            }

            // Mọi điều kiện đã đạt, bắt đầu sửa. Một lỗi hệ thống từ đây trở đi làm rollback toàn bộ transaction.
            var created = new Dictionary<int, LoanRecord>();
            foreach (var plan in plans)
            {
                var transition = CopyStateMachine.Apply(plan.Copy.Status, plan.Event);
                if (!transition.IsSuccess) return transition.Violation!;

                if (plan.Reservation is { } reservation)
                {
                    var completed = ReservationStateMachine.Apply(reservation.Status, ReservationEvent.Complete);
                    if (!completed.IsSuccess) return completed.Violation!;
                    reservation.Status = completed.Value;
                    reservation.ProcessedAt = now;
                }

                plan.Copy.Status = transition.Value.To;
                BookStock.Apply(books[plan.Copy.BookId], transition.Value.AvailableDelta); // BR-09: mượn từ đơn không trừ lần hai

                var number = await repository.NextLoanNumberAsync(ct);
                var loan = new LoanRecord
                {
                    Code = $"TX-{number:D4}",
                    ReaderId = reader.UserId,
                    BookCopyId = plan.Copy.BookCopyId,
                    BookId = plan.Copy.BookId,
                    ReservationId = plan.Reservation?.ReservationId,
                    BorrowDate = now,
                    DueDate = LoanRules.DueDate(now, parameters.LoanDays), // BR-02, chốt theo LoanDays lúc mượn (BR-35)
                    Status = LoanStatus.Borrowed
                };
                await repository.AddLoanAsync(loan, ct);
                created[loan.BookCopyId] = loan;
            }

            await repository.SaveChangesAsync(ct);
            return Result<IReadOnlyList<LoanRecord>>.Ok(bookCopyIds.Select(id => created[id]).ToList());
        }, ct);
    }

    private readonly record struct BorrowPlan(CopyRecord Copy, CopyEvent Event, ReservationRecord? Reservation);

    /// <summary>
    /// BR-07 điều kiện 1, BR-13: bản Available (tình trạng dùng được) mượn tại quầy; bản Reserved chỉ mượn được khi giữ cho
    /// đúng độc giả này bằng đơn Confirmed còn hạn. Mọi trường hợp khác là <c>COPY_NOT_AVAILABLE</c>.
    /// </summary>
    private async Task<Result<BorrowPlan>> PlanAsync(CopyRecord copy, int readerId, DateTimeOffset now, CancellationToken ct)
    {
        switch (copy.Status)
        {
            case CopyStatus.Available when IsUsable(copy):
                return new BorrowPlan(copy, CopyEvent.BorrowAtCounter, null);

            case CopyStatus.Reserved when IsUsable(copy): // D-05: bản đã giữ rồi bị đổi sang Damaged/Lost thì không cho mượn
                var reservation = await repository.LockOpenReservationOfCopyAsync(copy.BookCopyId, ct);
                var borrowable = reservation is not null
                    && reservation.ReaderId == readerId
                    && reservation.Status == ReservationStatus.Confirmed
                    && now <= reservation.ExpiresAt; // cùng biên với ReservationService: đúng ExpiresAt vẫn còn hiệu lực
                return borrowable
                    ? new BorrowPlan(copy, CopyEvent.BorrowFromReservation, reservation)
                    : Violations.CopyNotAvailable();

            default:
                return Violations.CopyNotAvailable();
        }
    }

    /// <summary>
    /// BR-01: đang mượn tính cả sách quá hạn. BR-17: phiếu Borrowed đã quá DueDate theo ngày lịch Việt Nam được coi là
    /// Overdue ngay cả khi job đánh dấu chưa chạy, nên không thể mượn tiếp chỉ vì job chạy trễ.
    /// </summary>
    private static BorrowEligibilityContext ContextOf(ReaderRecord reader, IReadOnlyList<LoanRecord> openLoans, DateTimeOffset now)
    {
        var open = openLoans.Where(l => l.Status != LoanStatus.Returned).ToList();
        var overdue = open.Count(l => LoanRules.StatusAt(l.Status, l.DueDate, now) == LoanStatus.Overdue);
        return new BorrowEligibilityContext(reader.Status, open.Count, overdue, reader.UnpaidFineAmount);
    }
}
