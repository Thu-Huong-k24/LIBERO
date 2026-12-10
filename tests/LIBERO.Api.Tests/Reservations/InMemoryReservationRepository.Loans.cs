using LIBERO.Api.Persistence;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Reservations;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using Xunit;

namespace LIBERO.Api.Tests.Reservations;

// Phần ILoanRepository (BE-302) của repository giả: cùng dữ liệu và cùng cơ chế transaction/rollback với đặt giữ.
public sealed partial class InMemoryReservationRepository
{
    private int _nextLoanNumber = 2400;
    private int _nextLoanId;
    private int _nextFineId;

    /// <summary>Mô phỏng giao dịch khác commit xen vào giữa lúc service đọc độc giả và lúc khóa dòng độc giả.</summary>
    public Action<InMemoryReservationRepository, int>? BeforeLockReader { get; set; }

    /// <summary>Mô phỏng giao dịch khác commit xen vào giữa lúc service đọc độc giả và lúc khóa các bản sao của giỏ.</summary>
    public Action<InMemoryReservationRepository, IReadOnlyCollection<int>>? BeforeLockCopyIds { get; set; }

    /// <summary>Mô phỏng giao dịch khác commit xen vào giữa lúc service đọc phiếu và lúc khóa dòng phiếu.</summary>
    public Action<InMemoryReservationRepository, int>? BeforeLockLoan { get; set; }

    /// <summary>Mô phỏng giao dịch khác commit xen vào lúc khóa dòng khoản phạt.</summary>
    public Action<InMemoryReservationRepository, int>? BeforeLockFine { get; set; }

    /// <summary>Gây lỗi hệ thống sau khi đã ghi <see cref="ThrowOnAddLoanAfter"/> phiếu, để kiểm tra rollback cả giỏ (BR-38).</summary>
    public int? ThrowOnAddLoanAfter { get; set; }

    /// <summary>Gây lỗi hệ thống sau khi đã ghi <see cref="ThrowOnAddFineAfter"/> khoản phạt, để kiểm tra rollback trả sách (BR-38).</summary>
    public int? ThrowOnAddFineAfter { get; set; }

    private int _loansAdded;
    private int _finesAdded;

    // ---------- Dữ liệu mẫu ----------

    /// <summary>Thêm phiếu đang mở cho độc giả trên một bản sao mới (Borrowed), đã trừ tồn như một lần mượn thật.</summary>
    public LoanRecord AddOpenLoan(int readerId, DateTimeOffset borrowedAt, DateTimeOffset dueAt, LoanStatus status = LoanStatus.Borrowed)
    {
        var bookId = 1000 + Books.Count + 1;
        var copyId = 5000 + Copies.Count + 1;
        Books[bookId] = new BookRecord { BookId = bookId, Title = $"Sách {bookId}", Price = 100_000m, TotalCopies = 1, AvailableCopies = 0 };
        Copies[copyId] = new CopyRecord { BookCopyId = copyId, BookId = bookId, Barcode = $"LB-{copyId:D6}", Status = CopyStatus.Borrowed };
        var loan = new LoanRecord
        {
            LoanId = ++_nextLoanId, Code = $"TX-{++_nextLoanNumber:D4}", ReaderId = readerId, BookCopyId = copyId, BookId = bookId,
            BorrowDate = borrowedAt, DueDate = dueAt, Status = status
        };
        Loans[loan.LoanId] = loan;
        return loan;
    }

    // ---------- ILoanRepository ----------

    public Task<ReaderRecord?> FindReaderByCodeAsync(string userCode, CancellationToken ct = default)
        => Task.FromResult(Readers.Values.FirstOrDefault(r => r.UserCode == userCode) is { } r ? CloneReader(r) : null);

    public Task<ReaderRecord?> LockReaderAsync(int userId, CancellationToken ct = default)
    {
        BeforeLockReader?.Invoke(this, userId);
        LockLog.Add($"reader:{userId}");
        return Task.FromResult(Readers.GetValueOrDefault(userId));
    }

    public Task<IReadOnlyList<LoanRecord>> GetOpenLoansAsync(int readerId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<LoanRecord>>(
            Loans.Values.Where(l => l.ReaderId == readerId && l.Status is LoanStatus.Borrowed or LoanStatus.Overdue)
                .OrderBy(l => l.LoanId).ToList());

    public Task<IReadOnlyList<CopyRecord>> LockCopiesAsync(IReadOnlyCollection<int> bookCopyIds, CancellationToken ct = default)
    {
        BeforeLockCopyIds?.Invoke(this, bookCopyIds);
        var copies = bookCopyIds.Distinct().Order().Where(Copies.ContainsKey).Select(id => Copies[id]).ToList();
        LockLog.Add($"copies:{string.Join(',', copies.Select(c => c.BookCopyId))}");
        return Task.FromResult<IReadOnlyList<CopyRecord>>(copies);
    }

    public Task<ReservationRecord?> LockOpenReservationOfCopyAsync(int bookCopyId, CancellationToken ct = default)
    {
        var reservation = Reservations.Values.SingleOrDefault(r => r.BookCopyId == bookCopyId && ReservationStateMachine.IsOpen(r.Status));
        if (reservation is not null) LockLog.Add($"reservation:{reservation.ReservationId}");
        return Task.FromResult(reservation);
    }

    public Task<IReadOnlyList<BookRecord>> LockBooksAsync(IReadOnlyCollection<int> bookIds, CancellationToken ct = default)
    {
        var books = bookIds.Distinct().Order().Where(Books.ContainsKey).Select(id => Books[id]).ToList();
        LockLog.Add($"books:{string.Join(',', books.Select(b => b.BookId))}");
        return Task.FromResult<IReadOnlyList<BookRecord>>(books);
    }

    public Task<int> NextLoanNumberAsync(CancellationToken ct = default) => Task.FromResult(++_nextLoanNumber);

    public Task AddLoanAsync(LoanRecord loan, CancellationToken ct = default)
    {
        if (ThrowOnAddLoanAfter is { } limit && _loansAdded++ >= limit)
            throw new InvalidOperationException("Lỗi hệ thống giả lập khi ghi phiếu mượn.");
        loan.LoanId = ++_nextLoanId;
        Loans[loan.LoanId] = loan;
        return Task.CompletedTask;
    }

    public Task<LoanRecord?> FindOpenLoanByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        var copy = Copies.Values.FirstOrDefault(c => string.Equals(c.Barcode, barcode, StringComparison.OrdinalIgnoreCase));
        if (copy is null) return Task.FromResult<LoanRecord?>(null);

        var loan = Loans.Values.FirstOrDefault(l =>
            l.BookCopyId == copy.BookCopyId && l.Status is LoanStatus.Borrowed or LoanStatus.Overdue);
        return Task.FromResult(loan is null ? null : CloneLoan(loan));
    }

    public Task<LoanRecord?> FindLoanAsync(int loanId, CancellationToken ct = default)
        => Task.FromResult(Loans.TryGetValue(loanId, out var l) ? CloneLoan(l) : null);

    public Task<LoanRecord?> LockLoanAsync(int loanId, CancellationToken ct = default)
    {
        BeforeLockLoan?.Invoke(this, loanId);
        LockLog.Add($"loan:{loanId}");
        return Task.FromResult(Loans.GetValueOrDefault(loanId));
    }

    public Task AddFineAsync(FineRecord fine, CancellationToken ct = default)
    {
        if (ThrowOnAddFineAfter is { } limit && _finesAdded++ >= limit)
            throw new InvalidOperationException("Lỗi hệ thống giả lập khi ghi khoản phạt.");
        if (Fines.Values.Any(f => f.LoanId == fine.LoanId && f.FineType == fine.FineType))
            throw new InvalidOperationException($"Trùng khoản phạt ({fine.LoanId}, {fine.FineType}).");

        fine.FineId = ++_nextFineId;
        Fines[fine.FineId] = fine;
        if (fine.Status == FineStatus.Unpaid && Readers.TryGetValue(fine.ReaderId, out var reader))
            reader.UnpaidFineAmount += fine.Amount;
        return Task.CompletedTask;
    }

    public Task<FineRecord?> LockFineAsync(int fineId, CancellationToken ct = default)
    {
        BeforeLockFine?.Invoke(this, fineId);
        LockLog.Add($"fine:{fineId}");
        return Task.FromResult(Fines.GetValueOrDefault(fineId));
    }

    public Task<bool> HasActiveReservationByOthersAsync(int bookId, int readerId, DateTimeOffset now, CancellationToken ct = default)
        => Task.FromResult(Reservations.Values.Any(r =>
            r.BookId == bookId
            && r.ReaderId != readerId
            && ReservationStateMachine.IsOpen(r.Status)
            && r.ExpiresAt >= now));

    private static ReaderRecord CloneReader(ReaderRecord r) => new()
    {
        UserId = r.UserId, UserCode = r.UserCode, FullName = r.FullName, Email = r.Email, Status = r.Status, UnpaidFineAmount = r.UnpaidFineAmount
    };

    private static LoanRecord CloneLoan(LoanRecord l) => new()
    {
        LoanId = l.LoanId, Code = l.Code, ReaderId = l.ReaderId, BookCopyId = l.BookCopyId, BookId = l.BookId,
        ReservationId = l.ReservationId, BorrowDate = l.BorrowDate, DueDate = l.DueDate, RenewCount = l.RenewCount,
        Status = l.Status, ReturnDate = l.ReturnDate, ReturnCondition = l.ReturnCondition
    };

    private static FineRecord CloneFine(FineRecord f) => new()
    {
        FineId = f.FineId, LoanId = f.LoanId, LoanCode = f.LoanCode, ReaderId = f.ReaderId, FineType = f.FineType,
        OverdueDays = f.OverdueDays, Amount = f.Amount, Reason = f.Reason, Status = f.Status,
        AssessedAt = f.AssessedAt, PaidAt = f.PaidAt, CollectedBy = f.CollectedBy, PaymentMethod = f.PaymentMethod
    };

    // ---------- Bất biến mượn (AC-04, BR-09, BR-13, BR-38) ----------

    /// <summary>
    /// Ngoài <see cref="AssertConsistent"/>: mỗi bản sao Borrowed có đúng một phiếu mở và ngược lại, mỗi độc giả không vượt
    /// <paramref name="maxBooks"/> phiếu mở, đơn Completed đều có đúng một phiếu cùng độc giả và bản sao (BR-13).
    /// Chỉ dùng cho test mượn: test đặt giữ cũ tự đặt bản sao Borrowed mà không có phiếu.
    /// </summary>
    public void AssertLoansConsistent(int maxBooks)
    {
        AssertConsistent();

        var open = Loans.Values.Where(l => l.Status is LoanStatus.Borrowed or LoanStatus.Overdue).ToList();
        Assert.Equal(open.Count, open.Select(l => l.BookCopyId).Distinct().Count()); // BR-38: một phiếu mở mỗi bản sao
        foreach (var l in open) Assert.Equal(CopyStatus.Borrowed, Copies[l.BookCopyId].Status);
        foreach (var c in Copies.Values.Where(c => c.Status == CopyStatus.Borrowed))
            Assert.Contains(open, l => l.BookCopyId == c.BookCopyId);

        foreach (var loan in Loans.Values)
        {
            if (loan.Status == LoanStatus.Returned)
            {
                Assert.NotNull(loan.ReturnDate);
                Assert.NotNull(loan.ReturnCondition);
            }
            else
            {
                Assert.Null(loan.ReturnDate);
                Assert.Null(loan.ReturnCondition);
            }
        }

        Assert.All(open.GroupBy(l => l.ReaderId), g => Assert.InRange(g.Count(), 1, maxBooks)); // BR-01

        Assert.All(Fines.Values.GroupBy(f => (f.LoanId, f.FineType)), g => Assert.Single(g));
        foreach (var fine in Fines.Values)
        {
            Assert.True(fine.Amount > 0m);
            if (fine.FineType == FineType.Overdue) Assert.True(fine.OverdueDays > 0);
            else Assert.Equal(0, fine.OverdueDays);

            if (fine.Status == FineStatus.Paid)
            {
                Assert.NotNull(fine.PaidAt);
                Assert.Equal("Cash", fine.PaymentMethod);
            }
            else
            {
                Assert.Null(fine.PaidAt);
                Assert.Null(fine.PaymentMethod);
            }
        }

        foreach (var completed in Reservations.Values.Where(r => r.Status == Contracts.Reservations.ReservationStatus.Completed))
        {
            var loan = Assert.Single(Loans.Values, l => l.ReservationId == completed.ReservationId);
            Assert.Equal(completed.ReaderId, loan.ReaderId);
            Assert.Equal(completed.BookCopyId, loan.BookCopyId);
        }
        Assert.All(Loans.Values.Where(l => l.ReservationId is not null),
            l => Assert.Equal(Contracts.Reservations.ReservationStatus.Completed, Reservations[l.ReservationId!.Value].Status));
    }
}
