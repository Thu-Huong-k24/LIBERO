using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Persistence;

/// <summary>
/// Phần dùng chung của hai repository lưu thông (<c>EfReservationRepository</c>, <c>EfLoanRepository</c>, D-30): theo dõi bản sao,
/// đầu sách, đơn đặt giữ đã khóa dưới dạng record; đồng bộ record về entity khi lưu; đọc đầu sách và độc giả (kèm nợ phạt).
/// Trước đây hai repository chép lại phần này (~100 dòng): thêm một trường vào record mà quên sửa một bên thì thay đổi bị bỏ qua mà không lỗi.
/// Lớp con thêm phần riêng (phiếu, khoản phạt) qua <see cref="ApplyOwnChanges"/>, <see cref="AfterSaved"/> và <see cref="ResetOwnTracking"/>.
/// </summary>
public abstract class CirculationRepositoryBase(LiberoDbContext db) : EfUnitOfWork(db)
{
    private readonly Dictionary<CopyRecord, BookCopy> _trackedCopies = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<BookRecord, Book> _trackedBooks = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ReservationRecord, Reservation> _trackedReservations = new(ReferenceEqualityComparer.Instance);

    public async Task<BookRecord?> FindBookAsync(int bookId, CancellationToken ct = default)
    {
        var dbBookId = IdConversion.ToDb(bookId);
        var row = await Db.Books
            .AsNoTracking()
            .Where(b => b.BookId == dbBookId)
            .Select(b => new { b.BookId, b.Title, b.Price, b.IsActive, b.TotalCopies, b.AvailableCopies })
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

    /// <summary>Đọc độc giả đầu tiên của <paramref name="users"/> (theo <c>UserId</c>) kèm tổng nợ phạt Unpaid hiện tại (BR-07, BR-12).</summary>
    protected async Task<ReaderRecord?> ReadReaderAsync(IQueryable<User> users, CancellationToken ct)
    {
        var row = await users
            .AsNoTracking()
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

    protected CopyRecord TrackCopy(BookCopy entity)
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

    /// <summary>Bản sao đã khóa trong giao dịch hiện tại (nếu có), để khỏi đọc lại DB.</summary>
    protected CopyRecord? FindTrackedCopy(int bookCopyId) => _trackedCopies.Keys.FirstOrDefault(c => c.BookCopyId == bookCopyId);

    protected BookRecord TrackBook(Book entity)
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

    protected ReservationRecord TrackReservation(Reservation entity)
    {
        var record = ToReservationRecord(entity);
        _trackedReservations[record] = entity;
        return record;
    }

    /// <summary>Đơn vừa thêm (đã có id sau khi lưu) được theo dõi như đơn đã khóa.</summary>
    protected void TrackReservation(ReservationRecord record, Reservation entity) => _trackedReservations[record] = entity;

    protected static ReservationRecord ToReservationRecord(Reservation entity) => new()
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

    public sealed override async Task SaveChangesAsync(CancellationToken ct = default)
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

        ApplyOwnChanges();
        await base.SaveChangesAsync(ct);
        AfterSaved();
    }

    /// <summary>Đồng bộ record riêng của lớp con về entity, ngay trước khi lưu.</summary>
    protected virtual void ApplyOwnChanges() { }

    /// <summary>Gán id sinh ra cho record vừa thêm, ngay sau khi lưu.</summary>
    protected virtual void AfterSaved() { }

    protected virtual void ResetOwnTracking() { }

    protected sealed override void ResetTracking()
    {
        _trackedCopies.Clear();
        _trackedBooks.Clear();
        _trackedReservations.Clear();
        ResetOwnTracking();
    }
}
