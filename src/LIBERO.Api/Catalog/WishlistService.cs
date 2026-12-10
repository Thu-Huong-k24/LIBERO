using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LIBERO.Api.Catalog;

public interface IWishlistService
{
    Task AddToWishlistAsync(int readerId, int bookId, CancellationToken ct = default);
    Task RemoveFromWishlistAsync(int readerId, int bookId, CancellationToken ct = default);
    Task<PagedResult<BookSummaryDto>> GetWishlistAsync(int readerId, PagedQuery query, CancellationToken ct = default);
}

/// <summary>Danh sách yêu thích của độc giả đang đăng nhập (BE-207, CONTRACT_MAPPING #27–#29, FR-WISH-01/02, BR-21).</summary>
public sealed class WishlistService(LiberoDbContext db) : IWishlistService
{
    public async Task AddToWishlistAsync(int readerId, int bookId, CancellationToken ct = default)
    {
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbBookId = IdConversion.ToDb(bookId);
        var bookExists = await db.Books.AsNoTracking()
            .AnyAsync(b => b.BookId == dbBookId && b.IsActive, ct);
        if (!bookExists)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbUserId = IdConversion.ToDb(readerId);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO wishlists (user_id, book_id) VALUES ({dbUserId}, {dbBookId}) ON CONFLICT (user_id, book_id) DO NOTHING",
            ct);
    }
    public async Task RemoveFromWishlistAsync(int readerId, int bookId, CancellationToken ct = default)
    {
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbBookId = IdConversion.ToDb(bookId);
        var bookExists = await db.Books.AsNoTracking()
            .AnyAsync(b => b.BookId == dbBookId, ct);
        if (!bookExists)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbUserId = IdConversion.ToDb(readerId);
        await db.Wishlists
            .Where(w => w.UserId == dbUserId && w.BookId == dbBookId)
            .ExecuteDeleteAsync(ct);
    }
    public async Task<PagedResult<BookSummaryDto>> GetWishlistAsync(int readerId, PagedQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidatePaging(query);

        var dbUserId = IdConversion.ToDb(readerId);
        var baseQuery =
            from w in db.Wishlists.AsNoTracking()
            join b in db.Books.AsNoTracking() on w.BookId equals b.BookId
            where w.UserId == dbUserId && b.IsActive
            select new { w.CreatedAt, Book = b };

        var totalCount = await baseQuery.CountAsync(ct);
        if (!Paging.TryGetOffset(query.Page, query.PageSize, totalCount, out var offset))
            return Paging.Empty<BookSummaryDto>(query.Page, query.PageSize, totalCount);

        var items = await BookSummaryProjection.ProjectBookSummariesAsync(
            baseQuery
                .OrderByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Book.BookId)
                .Skip(offset)
                .Take(query.PageSize)
                .Select(x => x.Book),
            ct);

        return Paging.Of<BookSummaryDto>(items, query.Page, query.PageSize, totalCount);
    }
    private static void ValidatePaging(PagedQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        Paging.CollectErrors(query, errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }
}
