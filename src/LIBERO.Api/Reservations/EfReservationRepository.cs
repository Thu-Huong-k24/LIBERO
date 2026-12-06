using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Reservations;

/// <summary>
/// Cài đặt PostgreSQL/EF Core cho <see cref="IReservationRepository"/> (BE-301, BR-38, BR-39).
/// Dùng <see cref="RowLockExtensions"/> để khóa hàng theo thứ tự chuẩn: bản sao → đơn → đầu sách.
/// </summary>
public sealed class EfReservationRepository(LiberoDbContext db) : EfUnitOfWork(db), IReservationRepository
{
    private readonly Dictionary<CopyRecord, BookCopy> _trackedCopies = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<BookRecord, Book> _trackedBooks = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ReservationRecord, Reservation> _trackedReservations = new(ReferenceEqualityComparer.Instance);
    private readonly List<(ReservationRecord Record, Reservation Entity)> _pendingReservations = [];

    public async Task<ReaderRecord?> FindReaderAsync(int userId, CancellationToken ct = default)
    {
        var dbUserId = IdConversion.ToDb(userId);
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

        if (row is null) return null;

        return new ReaderRecord
        {
            UserId = IdConversion.ToContract(row.UserId),
            UserCode = row.UserCode,
            FullName = row.FullName,
            Email = row.Email,
            Status = row.Status,
            UnpaidFineAmount = row.UnpaidFineAmount
        };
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

        return row is null ? null : new BookRecord
        {
            BookId = IdConversion.ToContract(row.BookId),
            Title = row.Title,
            Price = row.Price,
            IsActive = row.IsActive,
            TotalCopies = row.TotalCopies,
            AvailableCopies = row.AvailableCopies
        };
    }

    public async Task<IReadOnlyList<CopyRecord>> LockCopiesOfBookAsync(int bookId, CancellationToken ct = default)
    {
        var entities = await Db.LockCopiesOfBookAsync(IdConversion.ToDb(bookId), ct);
        return entities.Select(TrackCopy).ToList();
    }

    public async Task<CopyRecord?> LockCopyAsync(int bookCopyId, CancellationToken ct = default)
    {
        var entity = (await Db.LockBookCopiesAsync([IdConversion.ToDb(bookCopyId)], ct)).SingleOrDefault();
        return entity is null ? null : TrackCopy(entity);
    }

    public async Task<BookRecord?> LockBookAsync(int bookId, CancellationToken ct = default)
    {
        var entity = (await Db.LockBooksAsync([IdConversion.ToDb(bookId)], ct)).SingleOrDefault();
        return entity is null ? null : TrackBook(entity);
    }

    public Task<bool> HasOpenReservationAsync(int readerId, int bookId, CancellationToken ct = default)
    {
        var dbUserId = IdConversion.ToDb(readerId);
        var dbBookId = IdConversion.ToDb(bookId);
        return Db.Reservations
            .AsNoTracking()
            .AnyAsync(r => r.UserId == dbUserId
                && r.BookId == dbBookId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed), ct);
    }

    public async Task<ReservationRecord?> FindReservationAsync(int reservationId, CancellationToken ct = default)
    {
        var dbId = IdConversion.ToDb(reservationId);
        var entity = await Db.Reservations.AsNoTracking().SingleOrDefaultAsync(r => r.ReservationId == dbId, ct);
        return entity is null ? null : ToReservationRecord(entity);
    }

    public async Task<ReservationRecord?> LockReservationAsync(int reservationId, CancellationToken ct = default)
    {
        var entity = await Db.LockReservationAsync(IdConversion.ToDb(reservationId), ct);
        return entity is null ? null : TrackReservation(entity);
    }

    public async Task<IReadOnlyList<ReservationRecord>> FindOpenExpiredAsync(
        DateTimeOffset now, int afterReservationId, int limit, CancellationToken ct = default)
    {
        var afterId = IdConversion.ToDb(afterReservationId);
        var entities = await Db.Reservations
            .AsNoTracking()
            .Where(r => (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ExpirationDate < now
                && r.ReservationId > afterId)
            .OrderBy(r => r.ReservationId)
            .Take(limit)
            .ToListAsync(ct);

        return entities.Select(ToReservationRecord).ToList();
    }

    public async Task<int> NextReservationNumberAsync(CancellationToken ct = default)
    {
        var next = await Db.Database
            .SqlQueryRaw<long>($"SELECT nextval('{SequenceNames.ReservationCode}') AS \"Value\"")
            .SingleAsync(ct);
        return IdConversion.ToContract(next);
    }

    public Task AddReservationAsync(ReservationRecord reservation, CancellationToken ct = default)
    {
        var entity = new Reservation
        {
            ReservationCode = reservation.Code,
            UserId = IdConversion.ToDb(reservation.ReaderId),
            BookId = IdConversion.ToDb(reservation.BookId),
            BookCopyId = reservation.BookCopyId > 0 ? IdConversion.ToDb(reservation.BookCopyId) : null,
            ReservedAt = reservation.ReservedAt,
            ExpirationDate = reservation.ExpiresAt,
            Status = reservation.Status,
            ConfirmedBy = reservation.ConfirmedBy is { } confirmedBy ? IdConversion.ToDb(confirmedBy) : null,
            ConfirmedAt = reservation.Status == ReservationStatus.Confirmed ? reservation.ProcessedAt : null,
            ClosedAt = ReservationStateMachine.IsOpen(reservation.Status) ? null : reservation.ProcessedAt
        };
        Db.Reservations.Add(entity);
        _pendingReservations.Add((reservation, entity));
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
                    entity.ConfirmedBy = null;
                    entity.ConfirmedAt = null;
                    entity.ClosedAt = null;
                    break;
                case ReservationStatus.Confirmed:
                    entity.ConfirmedBy = record.ConfirmedBy is { } confirmedBy ? IdConversion.ToDb(confirmedBy) : null;
                    entity.ConfirmedAt = record.ProcessedAt;
                    entity.ClosedAt = null;
                    break;
                default:
                    entity.ClosedAt = record.ProcessedAt;
                    break;
            }
        }

        await base.SaveChangesAsync(ct);

        foreach (var (record, entity) in _pendingReservations)
        {
            record.ReservationId = IdConversion.ToContract(entity.ReservationId);
            _trackedReservations[record] = entity;
        }
        _pendingReservations.Clear();
    }

    protected override void ResetTracking()
    {
        _trackedCopies.Clear();
        _trackedBooks.Clear();
        _trackedReservations.Clear();
        _pendingReservations.Clear();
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

    private ReservationRecord TrackReservation(Reservation entity)
    {
        var record = ToReservationRecord(entity);
        _trackedReservations[record] = entity;
        return record;
    }

    private static ReservationRecord ToReservationRecord(Reservation entity) => new()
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
}

