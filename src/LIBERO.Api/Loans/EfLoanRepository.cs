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
/// Cài đặt PostgreSQL/EF Core cho <see cref="ILoanRepository"/> (BE-302, BE-303 phần DB): đọc điều kiện mượn (#32),
/// khóa/ghi phiếu mượn (#33), xem trước và xác nhận trả sách/tính phạt (#34–#35).
/// Thứ tự khóa (BR-38): độc giả → bản sao (tăng dần) → đơn đặt giữ/phiếu → đầu sách (tăng dần).
/// </summary>
public sealed class EfLoanRepository(LiberoDbContext db) : EfUnitOfWork(db), ILoanRepository
{
    private readonly Dictionary<CopyRecord, BookCopy> _trackedCopies = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<BookRecord, Book> _trackedBooks = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ReservationRecord, Reservation> _trackedReservations = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<LoanRecord, Loan> _trackedLoans = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<FineRecord, Fine> _trackedFines = new(ReferenceEqualityComparer.Instance);
    private readonly List<(LoanRecord Record, Loan Entity)> _pendingLoans = [];
    private readonly List<(FineRecord Record, Fine Entity)> _pendingFines = [];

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
            switch (record.Status)
            {
                case ReservationStatus.Pending:
                case ReservationStatus.Confirmed:
                    break;
                default:
                    entity.ClosedAt = record.ProcessedAt;
                    break;
            }
        }

        foreach (var (record, entity) in _trackedLoans)
        {
            entity.Status = record.Status;
            entity.ReturnDate = record.ReturnDate;
            entity.ReturnCondition = record.ReturnCondition;
            entity.RenewCount = (short)record.RenewCount;
            entity.DueDate = record.DueDate;
        }

        foreach (var (record, entity) in _trackedFines)
        {
            entity.Status = record.Status;
            entity.PaidAt = record.PaidAt;
            entity.CollectedBy = record.CollectedBy is { } collectedBy ? IdConversion.ToDb(collectedBy) : null;
            entity.PaymentMethod = record.PaymentMethod;
        }

        await base.SaveChangesAsync(ct);

        foreach (var (record, entity) in _pendingLoans)
            record.LoanId = IdConversion.ToContract(entity.LoanId);
        _pendingLoans.Clear();

        foreach (var (record, entity) in _pendingFines)
            record.FineId = IdConversion.ToContract(entity.FineId);
        _pendingFines.Clear();
    }

    protected override void ResetTracking()
    {
        _trackedCopies.Clear();
        _trackedBooks.Clear();
        _trackedReservations.Clear();
        _trackedLoans.Clear();
        _trackedFines.Clear();
        _pendingLoans.Clear();
        _pendingFines.Clear();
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

    public async Task<BookRecord?> FindBookAsync(int bookId, CancellationToken ct = default)
    {
        var dbBookId = IdConversion.ToDb(bookId);
        var row = await Db.Books
            .AsNoTracking()
            .Where(b => b.BookId == dbBookId)
            .Select(b => new
            {
                b.BookId,
                b.Title,
                b.Price,
                b.IsActive,
                b.TotalCopies,
                b.AvailableCopies
            })
            .SingleOrDefaultAsync(ct);

        return row is null
            ? null
            : new BookRecord
            {
                BookId = IdConversion.ToContract(row.BookId),
                Title = row.Title,
                Price = row.Price,
                IsActive = row.IsActive,
                TotalCopies = row.TotalCopies,
                AvailableCopies = row.AvailableCopies
            };
    }

    public async Task<LoanRecord?> FindOpenLoanByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        var normalized = barcode.Trim().ToLowerInvariant();
        var row = await Db.Loans
            .AsNoTracking()
            .Where(l => (l.Status == LoanStatus.Borrowed || l.Status == LoanStatus.Overdue)
                && l.BookCopy!.Barcode.ToLower() == normalized)
            .OrderBy(l => l.LoanId)
            .Select(l => new
            {
                l.LoanId,
                l.LoanCode,
                l.UserId,
                l.BookCopyId,
                BookId = l.BookCopy!.BookId,
                l.LibrarianId,
                l.ReservationId,
                l.BorrowDate,
                l.DueDate,
                l.RenewCount,
                l.Status,
                l.ReturnDate,
                l.ReturnCondition
            })
            .FirstOrDefaultAsync(ct);

        return row is null ? null : ToLoanRecord(
            row.LoanId, row.LoanCode, row.UserId, row.BookCopyId, row.BookId,
            row.LibrarianId, row.ReservationId, row.BorrowDate, row.DueDate,
            row.RenewCount, row.Status, row.ReturnDate, row.ReturnCondition);
    }

    public async Task<LoanRecord?> FindLoanAsync(int loanId, CancellationToken ct = default)
    {
        var dbLoanId = IdConversion.ToDb(loanId);
        var row = await Db.Loans
            .AsNoTracking()
            .Where(l => l.LoanId == dbLoanId)
            .Select(l => new
            {
                l.LoanId,
                l.LoanCode,
                l.UserId,
                l.BookCopyId,
                BookId = l.BookCopy!.BookId,
                l.LibrarianId,
                l.ReservationId,
                l.BorrowDate,
                l.DueDate,
                l.RenewCount,
                l.Status,
                l.ReturnDate,
                l.ReturnCondition
            })
            .SingleOrDefaultAsync(ct);

        return row is null ? null : ToLoanRecord(
            row.LoanId, row.LoanCode, row.UserId, row.BookCopyId, row.BookId,
            row.LibrarianId, row.ReservationId, row.BorrowDate, row.DueDate,
            row.RenewCount, row.Status, row.ReturnDate, row.ReturnCondition);
    }

    public async Task<LoanRecord?> LockLoanAsync(int loanId, CancellationToken ct = default)
    {
        var entity = await Db.LockLoanAsync(IdConversion.ToDb(loanId), ct);
        if (entity is null) return null;

        var copyId = IdConversion.ToContract(entity.BookCopyId);
        var trackedCopy = _trackedCopies.Keys.FirstOrDefault(c => c.BookCopyId == copyId);
        var bookId = trackedCopy is not null
            ? trackedCopy.BookId
            : IdConversion.ToContract(await Db.BookCopies.AsNoTracking()
                .Where(c => c.BookCopyId == entity.BookCopyId)
                .Select(c => c.BookId)
                .SingleAsync(ct));

        var record = ToLoanRecord(
            entity.LoanId, entity.LoanCode, entity.UserId, entity.BookCopyId, IdConversion.ToDb(bookId),
            entity.LibrarianId, entity.ReservationId, entity.BorrowDate, entity.DueDate,
            entity.RenewCount, entity.Status, entity.ReturnDate, entity.ReturnCondition);
        _trackedLoans[record] = entity;
        return record;
    }

    public Task AddFineAsync(FineRecord fine, CancellationToken ct = default)
    {
        var entity = new Fine
        {
            LoanId = IdConversion.ToDb(fine.LoanId),
            FineType = fine.FineType,
            OverdueDays = fine.OverdueDays,
            Amount = fine.Amount,
            Reason = fine.Reason,
            Status = fine.Status,
            AssessedAt = fine.AssessedAt,
            PaidAt = fine.PaidAt,
            CollectedBy = fine.CollectedBy is { } collectedBy ? IdConversion.ToDb(collectedBy) : null,
            PaymentMethod = fine.PaymentMethod
        };
        Db.Fines.Add(entity);
        _pendingFines.Add((fine, entity));
        return Task.CompletedTask;
    }

    public async Task<FineRecord?> LockFineAsync(int fineId, CancellationToken ct = default)
    {
        var entity = await Db.LockFineAsync(IdConversion.ToDb(fineId), ct);
        if (entity is null) return null;

        var loanMeta = await Db.Loans
            .AsNoTracking()
            .Where(l => l.LoanId == entity.LoanId)
            .Select(l => new { l.LoanCode, l.UserId })
            .SingleAsync(ct);

        var record = new FineRecord
        {
            FineId = IdConversion.ToContract(entity.FineId),
            LoanId = IdConversion.ToContract(entity.LoanId),
            LoanCode = loanMeta.LoanCode,
            ReaderId = IdConversion.ToContract(loanMeta.UserId),
            FineType = entity.FineType,
            OverdueDays = entity.OverdueDays,
            Amount = entity.Amount,
            Reason = entity.Reason,
            Status = entity.Status,
            AssessedAt = entity.AssessedAt,
            PaidAt = entity.PaidAt,
            CollectedBy = IdConversion.ToContract(entity.CollectedBy),
            PaymentMethod = entity.PaymentMethod
        };
        _trackedFines[record] = entity;
        return record;
    }

    public Task<bool> HasActiveReservationByOthersAsync(int bookId, int readerId, DateTimeOffset now, CancellationToken ct = default)
    {
        var dbBookId = IdConversion.ToDb(bookId);
        var dbReaderId = IdConversion.ToDb(readerId);
        return Db.Reservations
            .AsNoTracking()
            .AnyAsync(r => r.BookId == dbBookId
                && r.UserId != dbReaderId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ExpirationDate >= now, ct);
    }

    private static LoanRecord ToLoanRecord(
        long loanId,
        string loanCode,
        long userId,
        long bookCopyId,
        long bookId,
        long? librarianId,
        long? reservationId,
        DateTimeOffset borrowDate,
        DateTimeOffset dueDate,
        short renewCount,
        LoanStatus status,
        DateTimeOffset? returnDate,
        ReturnCondition? returnCondition) => new()
        {
            LoanId = IdConversion.ToContract(loanId),
            Code = loanCode,
            ReaderId = IdConversion.ToContract(userId),
            BookCopyId = IdConversion.ToContract(bookCopyId),
            BookId = IdConversion.ToContract(bookId),
            LibrarianId = IdConversion.ToContract(librarianId),
            ReservationId = IdConversion.ToContract(reservationId),
            BorrowDate = borrowDate,
            DueDate = dueDate,
            RenewCount = renewCount,
            Status = status,
            ReturnDate = returnDate,
            ReturnCondition = returnCondition
        };
}

