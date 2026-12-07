using LIBERO.Api.Data;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Loans;

/// <summary>
/// Cài đặt PostgreSQL/EF Core cho <see cref="ILoanRepository"/> (BE-302 phần DB).
/// Ngày 5 triển khai phần đọc cho <c>GET /api/readers/{code}/eligibility</c> (#32); các thao tác ghi/khóa giao dịch
/// mượn và trả sách sẽ hoàn thiện ở Ngày 6–8.
/// </summary>
public sealed class EfLoanRepository(LiberoDbContext db) : EfUnitOfWork(db), ILoanRepository
{
    public async Task<ReaderRecord?> FindReaderByCodeAsync(string userCode, CancellationToken ct = default)
    {
        var normalized = userCode.Trim().ToLowerInvariant();
        var row = await Db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Reader && u.UserCode.ToLower() == normalized)
            .OrderBy(u => u.UserId)
            .Select(u => new
            {
                u.UserId,
                u.UserCode,
                u.FullName,
                u.Email,
                u.Status,
                UnpaidFineAmount = Db.Fines
                    .Where(f => f.Status == FineStatus.Unpaid && f.Loan!.UserId == u.UserId)
                    .Sum(f => (decimal?)f.Amount) ?? 0m
            })
            .FirstOrDefaultAsync(ct);

        return row is null
            ? null
            : new ReaderRecord
            {
                UserId = IdConversion.ToContract(row.UserId),
                UserCode = row.UserCode,
                FullName = row.FullName,
                Email = row.Email,
                Status = row.Status,
                UnpaidFineAmount = row.UnpaidFineAmount
            };
    }

    public async Task<IReadOnlyList<LoanRecord>> GetOpenLoansAsync(int readerId, CancellationToken ct = default)
    {
        var dbUserId = IdConversion.ToDb(readerId);
        var rows = await Db.Loans
            .AsNoTracking()
            .Where(l => l.UserId == dbUserId && (l.Status == LoanStatus.Borrowed || l.Status == LoanStatus.Overdue))
            .OrderBy(l => l.LoanId)
            .Select(l => new
            {
                l.LoanId,
                l.LoanCode,
                l.UserId,
                l.BookCopyId,
                BookId = l.BookCopy!.BookId,
                l.ReservationId,
                l.BorrowDate,
                l.DueDate,
                l.RenewCount,
                l.Status,
                l.ReturnDate,
                l.ReturnCondition
            })
            .ToListAsync(ct);

        return rows.Select(l => new LoanRecord
        {
            LoanId = IdConversion.ToContract(l.LoanId),
            Code = l.LoanCode,
            ReaderId = IdConversion.ToContract(l.UserId),
            BookCopyId = IdConversion.ToContract(l.BookCopyId),
            BookId = IdConversion.ToContract(l.BookId),
            ReservationId = l.ReservationId is { } resId ? IdConversion.ToContract(resId) : null,
            BorrowDate = l.BorrowDate,
            DueDate = l.DueDate,
            RenewCount = l.RenewCount,
            Status = l.Status,
            ReturnDate = l.ReturnDate,
            ReturnCondition = l.ReturnCondition
        }).ToList();
    }

    public Task<ReaderRecord?> LockReaderAsync(int userId, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<IReadOnlyList<CopyRecord>> LockCopiesAsync(IReadOnlyCollection<int> bookCopyIds, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<ReservationRecord?> LockOpenReservationOfCopyAsync(int bookCopyId, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<IReadOnlyList<BookRecord>> LockBooksAsync(IReadOnlyCollection<int> bookIds, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<int> NextLoanNumberAsync(CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task AddLoanAsync(LoanRecord loan, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<BookRecord?> FindBookAsync(int bookId, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<LoanRecord?> FindOpenLoanByBarcodeAsync(string barcode, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<LoanRecord?> FindLoanAsync(int loanId, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task<LoanRecord?> LockLoanAsync(int loanId, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");

    public Task AddFineAsync(FineRecord fine, CancellationToken ct = default)
        => throw new NotSupportedException("Chưa triển khai ở Ngày 5 (#32); thuộc BE-302 Ngày 6 / BE-303 Ngày 7–8.");
}

