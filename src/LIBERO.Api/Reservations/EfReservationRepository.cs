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
public sealed class EfReservationRepository(LiberoDbContext db) : CirculationRepositoryBase(db), IReservationRepository
{
    private readonly List<(ReservationRecord Record, Reservation Entity)> _pendingReservations = [];

    public Task<ReaderRecord?> FindReaderAsync(int userId, CancellationToken ct = default)
    {
        var dbUserId = IdConversion.ToDb(userId);
        return ReadReaderAsync(Db.Users.Where(u => u.UserId == dbUserId), ct);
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

    protected override void AfterSaved()
    {
        foreach (var (record, entity) in _pendingReservations)
        {
            record.ReservationId = IdConversion.ToContract(entity.ReservationId);
            TrackReservation(record, entity);
        }
        _pendingReservations.Clear();
    }

    protected override void ResetOwnTracking() => _pendingReservations.Clear();
}
