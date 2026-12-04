using LIBERO.Api.Data;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Reservations;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Reservations;

/// <summary>Truy vấn đọc chiếu sang <see cref="ReservationDto"/> cho tầng API đặt giữ.</summary>
public sealed class ReservationQueries(LiberoDbContext db)
{
    public async Task<ReservationDto?> GetByIdAsync(int reservationId, CancellationToken ct = default)
    {
        var dbId = IdConversion.ToDb(reservationId);
        var row = await db.Reservations
            .AsNoTracking()
            .Where(r => r.ReservationId == dbId)
            .Select(r => new
            {
                r.ReservationId,
                r.ReservationCode,
                r.BookId,
                BookTitle = r.Book!.Title,
                r.Book.CoverImageUrl,
                ReaderUserCode = r.User!.UserCode,
                ReaderName = r.User.FullName,
                CopyBarcode = r.BookCopy != null ? r.BookCopy.Barcode : null,
                r.ReservedAt,
                r.ExpirationDate,
                r.Status,
                ProcessedAt = r.ClosedAt ?? r.ConfirmedAt
            })
            .SingleOrDefaultAsync(ct);

        return row is null ? null : new ReservationDto
        {
            ReservationId = IdConversion.ToContract(row.ReservationId),
            ReservationCode = row.ReservationCode,
            BookId = IdConversion.ToContract(row.BookId),
            BookTitle = row.BookTitle,
            CoverImageUrl = row.CoverImageUrl,
            ReaderUserCode = row.ReaderUserCode,
            ReaderName = row.ReaderName,
            CopyBarcode = row.CopyBarcode,
            ReservedAt = row.ReservedAt,
            ExpirationDate = row.ExpirationDate,
            Status = row.Status,
            ProcessedAt = row.ProcessedAt
        };
    }
}

