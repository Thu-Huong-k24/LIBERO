using System.Globalization;
using LIBERO.Api.Auditing;
using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;

namespace LIBERO.Api.Loans;

/// <summary>
/// Logic mượn/trả/gia hạn sách (FR-DESK-01…07, FR-REN-01, BR-01…03, BR-05…07, BR-09, BR-12, BR-13, BR-16…18, BR-32, BR-36, BR-38)
/// trên <see cref="ILoanRepository"/>. Kết quả là <see cref="Result{T}"/>; tầng endpoint đổi <see cref="RuleViolation"/>
/// sang <c>ApiException</c>. Kiểm tra thẻ gắn vào <c>ReadersController</c> (#32), lập phiếu/trả/gia hạn gắn vào <c>LoansController</c> (#33–#35, #37).
/// </summary>
public sealed class LoanService(
    ILoanRepository repository,
    IBusinessParametersProvider parametersProvider,
    TimeProvider clock,
    IAuditLogWriter? auditLog = null)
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
    /// Danh sách trả về theo đúng thứ tự <paramref name="bookCopyIds"/>. Mỗi phiếu ghi một dòng Audit Log (BR-36) cùng transaction.
    /// </summary>
    /// <param name="librarianId">Thủ thư lập phiếu (lấy từ JWT, không nhận từ request); null nếu không xác định.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="bookCopyIds"/> rỗng hoặc trùng id, hoặc mã thẻ trống: lỗi dữ liệu vào, tầng endpoint phải chặn trước
    /// bằng 400 kèm <c>FieldErrors</c> (UC-10 [E5]).
    /// </exception>
    public Task<Result<IReadOnlyList<LoanRecord>>> CreateAsync(
        string userCode, IReadOnlyList<int> bookCopyIds, int? librarianId = null, CancellationToken ct = default)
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
                    LibrarianId = librarianId,
                    ReservationId = plan.Reservation?.ReservationId,
                    BorrowDate = now,
                    DueDate = LoanRules.DueDate(now, parameters.LoanDays), // BR-02, chốt theo LoanDays lúc mượn (BR-35)
                    Status = LoanStatus.Borrowed
                };
                await repository.AddLoanAsync(loan, ct);
                created[loan.BookCopyId] = loan;

                auditLog?.Add(new AuditEntry(
                    AuditActions.LoanCreated,
                    EntityType: "Loan",
                    EntityId: loan.Code,
                    Details: new
                    {
                        after = new
                        {
                            status = LoanStatus.Borrowed.ToString(),
                            readerCode = reader.UserCode,
                            bookCopyId = loan.BookCopyId,
                            barcode = plan.Copy.Barcode,
                            borrowDate = loan.BorrowDate,
                            dueDate = loan.DueDate,
                            reservationId = loan.ReservationId
                        },
                        note = loan.ReservationId is null ? "Mượn tại quầy" : "Mượn từ đơn đặt giữ đã xác nhận"
                    },
                    ActorUserId: librarianId));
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

    // ===== Xem trước trả sách theo barcode (GET /api/loans/by-barcode/{barcode}, FR-DESK-04, BR-06, BR-17) =====

    /// <summary>
    /// Tra cứu phiếu đang mở theo barcode và tính phạt quá hạn tạm tính / đền bù dự kiến.
    /// Chỉ đọc: không đổi trạng thái phiếu và không tạo bản ghi phạt (BR-17).
    /// </summary>
    public async Task<Result<LoanReturnPreview>> PreviewReturnByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);

        var loan = await repository.FindOpenLoanByBarcodeAsync(barcode.Trim(), ct);
        if (loan is null) return Violations.LoanNotFound();

        var book = await repository.FindBookAsync(loan.BookId, ct);
        if (book is null) return Violations.BookNotFound();

        var parameters = await parametersProvider.GetAsync(ct);
        var now = clock.GetUtcNow();

        var effectiveStatus = LoanRules.StatusAt(loan.Status, loan.DueDate, now);
        var overdueDays = LoanRules.OverdueDays(loan.DueDate, now);
        var provisionalFine = LoanRules.ProvisionalFine(loan.DueDate, now, parameters.FineRate);
        var compensation = FineRules.Compensation(book.Price);

        return new LoanReturnPreview(loan, effectiveStatus, overdueDays, provisionalFine, book.Price, compensation);
    }

    // ===== Xác nhận trả sách và ghi nhận/thu phạt (POST /api/loans/{id}/return, FR-DESK-05…07) =====

    /// <summary>
    /// Trả sách trong một transaction (BR-38): khóa bản sao → khóa phiếu → khóa đầu sách.
    /// Good → bản sao Available (+1 tồn); Damaged/Lost → Withdrawn (không cộng tồn, BR-18).
    /// Tạo Fine quá hạn (BR-05) và/hoặc đền bù (BR-06); <paramref name="cashCollected"/> xác định Paid/Unpaid (BR-16).
    /// </summary>
    public Task<Result<ReturnLoanOutcome>> ReturnAsync(
        int loanId, ReturnCondition condition, bool cashCollected, int collectedByLibrarianId, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(condition), condition, null);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(collectedByLibrarianId);

        return repository.InTransactionAsync<ReturnLoanOutcome>(async () =>
        {
            var peek = await repository.FindLoanAsync(loanId, ct);
            if (peek is null) return Violations.LoanNotFound();

            // BR-38: thứ tự khóa toàn hệ thống: bản sao → phiếu → đầu sách.
            var copy = (await repository.LockCopiesAsync([peek.BookCopyId], ct)).SingleOrDefault();
            if (copy is null) return Violations.CopyNotFound();

            var loan = await repository.LockLoanAsync(loanId, ct);
            if (loan is null) return Violations.LoanNotFound();

            var nextLoanStatus = LoanStateMachine.Apply(loan.Status, LoanEvent.Return);
            if (!nextLoanStatus.IsSuccess) return nextLoanStatus.Violation!;

            var copyEvent = condition == ReturnCondition.Good ? CopyEvent.ReturnGood : CopyEvent.ReturnDamagedOrLost;
            var copyTransition = CopyStateMachine.Apply(copy.Status, copyEvent);
            if (!copyTransition.IsSuccess) return copyTransition.Violation!;

            // BR-21: đầu sách vô hiệu hóa vẫn phải cho phép trả sách đang mượn.
            var book = (await repository.LockBooksAsync([loan.BookId], ct)).SingleOrDefault();
            if (book is null) return Violations.BookNotFound();

            // Đọc đồng hồ và tham số sau khi đã giữ đủ khóa (BR-35).
            var now = clock.GetUtcNow();
            var parameters = await parametersProvider.GetAsync(ct);
            var settlement = FineRules.SettleReturn(loan.DueDate, now, condition, book.Price, parameters.FineRate);

            loan.Status = nextLoanStatus.Value;
            loan.ReturnDate = now;
            loan.ReturnCondition = condition;

            copy.Status = settlement.Copy.To;
            if (condition == ReturnCondition.Damaged) copy.Condition = CopyCondition.Damaged;
            else if (condition == ReturnCondition.Lost) copy.Condition = CopyCondition.Lost;

            BookStock.Apply(book, settlement.Copy.AvailableDelta);

            var createdFines = new List<FineRecord>(settlement.Fines.Count);
            foreach (var line in settlement.Fines)
            {
                var fine = new FineRecord
                {
                    LoanId = loan.LoanId,
                    LoanCode = loan.Code,
                    ReaderId = loan.ReaderId,
                    FineType = line.Type,
                    OverdueDays = line.Type == FineType.Overdue ? settlement.OverdueDays : 0,
                    Amount = line.Amount,
                    Reason = BuildFineReason(line.Type, loan.Code, settlement.OverdueDays),
                    Status = cashCollected ? FineStatus.Paid : FineStatus.Unpaid,
                    AssessedAt = now,
                    PaidAt = cashCollected ? now : null,
                    CollectedBy = cashCollected ? collectedByLibrarianId : null,
                    PaymentMethod = cashCollected ? "Cash" : null
                };
                await repository.AddFineAsync(fine, ct);
                createdFines.Add(fine);
            }

            await repository.SaveChangesAsync(ct);

            if (cashCollected && createdFines.Count > 0 && auditLog is not null)
            {
                foreach (var fine in createdFines)
                    AddFineCollectedAudit(fine, loan.Code, collectedByLibrarianId);

                await repository.SaveChangesAsync(ct);
            }

            return new ReturnLoanOutcome(loan, settlement.OverdueDays, settlement.Total, createdFines);
        }, ct);
    }

    // ===== Thu khoản phạt tồn đọng (PUT /api/fines/{id}/collect, BE-306, FR-DESK-07, BR-16, D-01) =====

    /// <summary>
    /// Thu tiền mặt cho một khoản phạt đang <see cref="FineStatus.Unpaid"/> trong transaction có khóa hàng
    /// <c>fines</c> (<c>SELECT … FOR UPDATE</c>): chuyển <c>Unpaid → Paid</c>, ghi <c>PaidAt</c>, <c>CollectedBy</c>
    /// và Audit Log "Thu tiền phạt" (BR-36). Thu trùng → 409 <c>FINE_ALREADY_PAID</c>.
    /// </summary>
    public Task<Result<FineRecord>> CollectFineAsync(
        int fineId, int collectedByLibrarianId, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(collectedByLibrarianId);
        if (fineId <= 0)
            return Task.FromResult<Result<FineRecord>>(Violations.FineNotFound());

        return repository.InTransactionAsync<FineRecord>(async () =>
        {
            var fine = await repository.LockFineAsync(fineId, ct);
            if (fine is null) return Violations.FineNotFound();
            if (fine.Status == FineStatus.Paid) return Violations.FineAlreadyPaid();

            var now = clock.GetUtcNow();
            fine.Status = FineStatus.Paid;
            fine.PaidAt = now;
            fine.CollectedBy = collectedByLibrarianId;
            fine.PaymentMethod = "Cash";

            AddFineCollectedAudit(fine, fine.LoanCode, collectedByLibrarianId);
            await repository.SaveChangesAsync(ct);
            return fine;
        }, ct);
    }

    private void AddFineCollectedAudit(FineRecord fine, string loanCode, int collectedByLibrarianId)
    {
        auditLog?.Add(new AuditEntry(
            AuditActions.FineCollected,
            EntityType: "Fine",
            EntityId: fine.FineId.ToString(CultureInfo.InvariantCulture),
            Details: new
            {
                before = new
                {
                    status = FineStatus.Unpaid.ToString(),
                    paidAt = (DateTimeOffset?)null,
                    collectedBy = (int?)null
                },
                after = new
                {
                    status = fine.Status.ToString(),
                    amount = fine.Amount,
                    fineType = fine.FineType.ToString(),
                    paidAt = fine.PaidAt,
                    collectedBy = fine.CollectedBy,
                    paymentMethod = fine.PaymentMethod
                },
                loanId = fine.LoanId,
                loanCode,
                note = fine.Reason
            },
            ActorUserId: collectedByLibrarianId));
    }

    private static string BuildFineReason(FineType type, string loanCode, int overdueDays) => type switch
    {
        FineType.Overdue => $"Trả sách quá hạn {overdueDays} ngày (phiếu {loanCode})",
        FineType.Damaged => $"Đền bù làm hỏng sách (phiếu {loanCode})",
        FineType.Lost => $"Đền bù làm mất sách (phiếu {loanCode})",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    // ===== Gia hạn phiếu mượn (POST /api/loans/{id}/renew, FR-REN-01, BR-03, UC-12) =====

    /// <summary>
    /// Gia hạn thêm 7 ngày (tối đa 1 lần) trong một transaction: kiểm chủ sở hữu (BR-32), khóa theo thứ tự
    /// độc giả → bản sao → phiếu (BR-38) để không deadlock với mượn/trả/đặt giữ, rồi kiểm đủ 4 điều kiện BR-03.
    /// </summary>
    public Task<Result<LoanRecord>> RenewAsync(int loanId, int readerId, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(loanId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readerId);

        return repository.InTransactionAsync<LoanRecord>(async () =>
        {
            var peek = await repository.FindLoanAsync(loanId, ct);
            if (peek is null) return Violations.LoanNotFound();
            if (peek.ReaderId != readerId) return Violations.NotLoanOwner();

            // BR-38: thứ tự khóa toàn hệ thống: độc giả → bản sao → phiếu → đầu sách.
            var reader = await repository.LockReaderAsync(peek.ReaderId, ct);
            if (reader is null) return Violations.ReaderNotFound();

            var copy = (await repository.LockCopiesAsync([peek.BookCopyId], ct)).SingleOrDefault();
            if (copy is null) return Violations.CopyNotFound();

            var loan = await repository.LockLoanAsync(loanId, ct);
            if (loan is null) return Violations.LoanNotFound();
            if (loan.ReaderId != readerId) return Violations.NotLoanOwner();

            // BR-38/39: khóa đầu sách để tuần tự hóa với đặt giữ cùng đầu sách (đọc "đơn đặt giữ của người khác" không bị lệch).
            var book = (await repository.LockBooksAsync([loan.BookId], ct)).SingleOrDefault();
            if (book is null) return Violations.BookNotFound();

            // Đọc đồng hồ sau khi đã giữ đủ khóa; kiểm đơn đặt giữ của người khác còn hiệu lực (BR-03 #4).
            var now = clock.GetUtcNow();
            var reservedByOthers = await repository.HasActiveReservationByOthersAsync(loan.BookId, readerId, now, ct);

            var evaluation = RenewalRules.Evaluate(new RenewalContext(
                loan.Status,
                loan.RenewCount,
                loan.DueDate,
                now,
                reader.UnpaidFineAmount > 0m,
                reservedByOthers));
            if (!evaluation.IsSuccess) return evaluation.Violation!;

            loan.DueDate = evaluation.Value.NewDueDate;
            loan.RenewCount = evaluation.Value.NewRenewCount;
            await repository.SaveChangesAsync(ct);

            return loan;
        }, ct);
    }
}
