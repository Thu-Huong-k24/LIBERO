using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Reservations;

/// <summary>Truy vấn đọc chiếu sang <see cref="ReservationDto"/> cho tầng API đặt giữ.</summary>
public sealed class ReservationQueries(LiberoDbContext db)
{
    public const int MaxPageSize = 100;

    public async Task<ReservationDto?> GetByIdAsync(int reservationId, CancellationToken ct = default)
    {
        var dbId = IdConversion.ToDb(reservationId);
        return await Project(db.Reservations.AsNoTracking().Where(r => r.ReservationId == dbId))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<PagedResult<ReservationDto>> GetPagedAsync(
        ReservationSearchQuery query, int? readerId, CancellationToken ct = default)
    {
        ValidateQuery(query);

        var q = db.Reservations.AsNoTracking();
        if (readerId.HasValue)
        {
            var dbReaderId = IdConversion.ToDb(readerId.Value);
            q = q.Where(r => r.UserId == dbReaderId);
        }

        if (query.Status.HasValue)
            q = q.Where(r => r.Status == query.Status.Value);

        var totalCount = await q.CountAsync(ct);
        var offset = ((long)query.Page - 1) * query.PageSize;
        if (offset >= totalCount || offset > int.MaxValue)
        {
            return new PagedResult<ReservationDto>
            {
                Items = Array.Empty<ReservationDto>(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        var items = await Project(q
                .OrderByDescending(r => r.ReservedAt)
                .ThenByDescending(r => r.ReservationId)
                .Skip((int)offset)
                .Take(query.PageSize))
            .ToArrayAsync(ct);

        return new PagedResult<ReservationDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    private static IQueryable<ReservationDto> Project(IQueryable<Reservation> query) =>
        query.Select(r => new ReservationDto
        {
            ReservationId = IdConversion.ToContract(r.ReservationId),
            ReservationCode = r.ReservationCode,
            BookId = IdConversion.ToContract(r.BookId),
            BookTitle = r.Book!.Title,
            CoverImageUrl = r.Book.CoverImageUrl,
            ReaderUserCode = r.User!.UserCode,
            ReaderName = r.User.FullName,
            CopyBarcode = r.BookCopy != null ? r.BookCopy.Barcode : null,
            ReservedAt = r.ReservedAt,
            ExpirationDate = r.ExpirationDate,
            Status = r.Status,
            ProcessedAt = r.ClosedAt ?? r.ConfirmedAt
        });

    private static void ValidateQuery(ReservationSearchQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (query.Page <= 0)
            errors[nameof(ReservationSearchQuery.Page)] = ["Số trang phải là số nguyên dương."];

        if (query.PageSize <= 0 || query.PageSize > MaxPageSize)
            errors[nameof(ReservationSearchQuery.PageSize)] = [$"Số dòng mỗi trang phải từ 1 đến {MaxPageSize}."];

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors[nameof(ReservationSearchQuery.Status)] = ["Trạng thái đơn đặt giữ không hợp lệ."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }
}
