using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Loans;

/// <summary>
/// Cài đặt PostgreSQL/EF Core cho <see cref="ILoanRepository"/> (BE-302 phần DB).
/// Phần đọc cho <c>GET /api/readers/{code}/eligibility</c> (#32) và phần khóa/ghi cho <c>POST /api/loans</c> (#33) đã cài;
/// các thao tác của trả sách (BE-303) vẫn chưa cài. Thứ tự khóa (BR-38): độc giả → bản sao (tăng dần) → đơn đặt giữ → đầu sách (tăng dần).
/// </summary>
public sealed class EfLoanRepository(LiberoDbContext db) : EfUnitOfWork(db), ILoanRepository
{
    private readonly Dictionary<CopyRecord, BookCopy> _trackedCopies = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<BookRecord, Book> _trackedBooks = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ReservationRecord, Reservation> _trackedReservations = new(ReferenceEqualityComparer.Instance);
    private readonly List<(LoanRecord Record, Loan Entity)> _pendingLoans = [];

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

    public async Task<ReaderRecord?> LockReaderAsync(int userId, CancellationToken ct = default)
    {
        var dbUserId = IdConversion.ToDb(userId);
        if (!await Db.LockReaderRowAsync(dbUserId, ct)) return null;

        // Đọc sau khi khóa: nợ phạt và trạng thái tài khoản phải là giá trị hiện tại (BR-12).
        var row = await Db.Users
            .AsNoTracking()
            .Where(u => u.UserId == dbUserId)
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
            .SingleOrDefaultAsync(ct);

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

    public async Task<IReadOnlyList<CopyRecord>> LockCopiesAsync(IReadOnlyCollection<int> bookCopyIds, CancellationToken ct = default)
    {
        var entities = await Db.LockBookCopiesAsync(bookCopyIds.Select(IdConversion.ToDb), ct);
        return entities.Select(TrackCopy).ToList();
    }

    public async Task<ReservationRecord?> LockOpenReservationOfCopyAsync(int bookCopyId, CancellationToken ct = default)
    {
        var entity = await Db.LockOpenReservationOfCopyAsync(IdConversion.ToDb(bookCopyId), ct);
        if (entity is null) return null;

        var record = new ReservationRecord
        {
            ReservationId = IdConversion.ToContract(entity.ReservationId),
            Code = entity.ReservationCode,
            ReaderId = IdConversion.ToContract(entity.UserId),
            BookId = IdConversion.ToContract(entity.BookId),
            BookCopyId = entity.BookCopyId is { } copyId ? IdConversion.ToContract(copyId) : 0,
            Status = entity.Status,
            ReservedAt = entity.ReservedAt,
            ExpiresAt = entity.ExpirationDate,
            ConfirmedBy = entity.ConfirmedBy is { } confirmedBy ? IdConversion.ToContract(confirmedBy) : null,
            ProcessedAt = entity.ClosedAt ?? entity.ConfirmedAt
        };
        _trackedReservations[record] = entity;
        return record;
    }

    public async Task<IReadOnlyList<BookRecord>> LockBooksAsync(IReadOnlyCollection<int> bookIds, CancellationToken ct = default)
    {
        var entities = await Db.LockBooksAsync(bookIds.Select(IdConversion.ToDb), ct);
        return entities.Select(TrackBook).ToList();
    }

    public async Task<int> NextLoanNumberAsync(CancellationToken ct = default)
    {
        var next = await Db.Database
            .SqlQueryRaw<long>($"SELECT nextval('{SequenceNames.LoanCode}') AS \"Value\"")
            .SingleAsync(ct);
        return IdConversion.ToContract(next);
    }

    public Task AddLoanAsync(LoanRecord loan, CancellationToken ct = default)
    {
        var entity = new Loan
        {
            LoanCode = loan.Code,
            UserId = IdConversion.ToDb(loan.ReaderId),
            BookCopyId = IdConversion.ToDb(loan.BookCopyId),
            LibrarianId = loan.LibrarianId is { } librarianId ? IdConversion.ToDb(librarianId) : null,
            ReservationId = loan.ReservationId is { } reservationId ? IdConversion.ToDb(reservationId) : null,
            BorrowDate = loan.BorrowDate,
            DueDate = loan.DueDate,
            RenewCount = (short)loan.RenewCount,
            Status = loan.Status
        };
        Db.Loans.Add(entity);
        _pendingLoans.Add((loan, entity));
        return Task.CompletedTask;
    }

    public override async Task SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var (record, entity) in _trackedCopies)
        {
            entity.Status = record.Status;
            entity.ConditionStatus = record.Condition;
        }

        foreach (var (record, entity) in _trackedBooks)
        {
            entity.IsActive = record.IsActive;
            entity.TotalCopies = record.TotalCopies;
            entity.AvailableCopies = record.AvailableCopies;
        }

        foreach (var (record, entity) in _trackedReservations)
        {
            entity.Status = record.Status;
            if (!ReservationStateMachine.IsOpen(record.Status))
                entity.ClosedAt = record.ProcessedAt;
        }

        await base.SaveChangesAsync(ct);

        foreach (var (record, entity) in _pendingLoans)
            record.LoanId = IdConversion.ToContract(entity.LoanId);
        _pendingLoans.Clear();
    }

    protected override void ResetTracking()
    {
        _trackedCopies.Clear();
        _trackedBooks.Clear();
        _trackedReservations.Clear();
        _pendingLoans.Clear();
    }

    private CopyRecord TrackCopy(BookCopy entity)
    {
        var record = new CopyRecord
        {
            BookCopyId = IdConversion.ToContract(entity.BookCopyId),
            BookId = IdConversion.ToContract(entity.BookId),
            Barcode = entity.Barcode,
            Status = entity.Status,
            Condition = entity.ConditionStatus
        };
        _trackedCopies[record] = entity;
        return record;
    }

    private BookRecord TrackBook(Book entity)
    {
        var record = new BookRecord
        {
            BookId = IdConversion.ToContract(entity.BookId),
            Title = entity.Title,
            Price = entity.Price,
            IsActive = entity.IsActive,
            TotalCopies = entity.TotalCopies,
            AvailableCopies = entity.AvailableCopies
        };
        _trackedBooks[record] = entity;
        return record;
    }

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

