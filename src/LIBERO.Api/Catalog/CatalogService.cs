using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Catalog;

public interface ICatalogService
{
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<PagedResult<BookSummaryDto>> SearchBooksAsync(BookSearchQuery query, UserRole callerRole, CancellationToken ct = default);
}

/// <summary>
/// Truy vấn danh mục sách và thể loại (BE-201: FR-CAT-01/02/03/05, BR-08, NFR-02).
/// </summary>
public sealed class CatalogService(LiberoDbContext db) : ICatalogService
{
    public const int MaxPageSize = 100;

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
    {
        var rows = await db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.CategoryName)
            .ThenBy(c => c.CategoryId)
            .Select(c => new
            {
                c.CategoryId,
                c.CategoryName,
                c.Description
            })
            .ToListAsync(ct);

        return rows
            .Select(c => new CategoryDto
            {
                CategoryId = IdConversion.ToContract(c.CategoryId),
                CategoryName = c.CategoryName,
                Description = c.Description
            })
            .ToArray();
    }

    public async Task<PagedResult<BookSummaryDto>> SearchBooksAsync(BookSearchQuery query, UserRole callerRole, CancellationToken ct = default)
    {
        ValidateSearchQuery(query);

        var booksQuery = db.Books.AsNoTracking();

        // CONTRACT_MAPPING #13: sách đã vô hiệu hóa (IsActive = false) bị ẩn với Reader.
        if (callerRole == UserRole.Reader)
            booksQuery = booksQuery.Where(b => b.IsActive);

        if (query.CategoryId.HasValue)
        {
            var categoryId = IdConversion.ToDb(query.CategoryId.Value);
            booksQuery = booksQuery.Where(b => b.CategoryId == categoryId);
        }

        if (query.Status.HasValue)
        {
            booksQuery = query.Status.Value switch
            {
                BookAvailabilityStatus.Available => booksQuery.Where(b => b.AvailableCopies > 3),
                BookAvailabilityStatus.Limited => booksQuery.Where(b => b.AvailableCopies >= 1 && b.AvailableCopies <= 3),
                BookAvailabilityStatus.Unavailable => booksQuery.Where(b => b.AvailableCopies == 0),
                _ => booksQuery
            };
        }

        var normalized = TextNormalizer.Normalize(query.Query);
        if (normalized.Length > 0)
        {
            var pattern = $"%{TextNormalizer.EscapeLikePattern(normalized)}%";
            if (IsIsbnLikeQuery(query.Query))
            {
                var normalizedIsbn = TextNormalizer.NormalizeIsbn(query.Query);
                var isbnPattern = $"%{TextNormalizer.EscapeLikePattern(normalizedIsbn)}%";
                booksQuery = booksQuery.Where(b =>
                    EF.Functions.Like(b.SearchText, pattern, "\\") ||
                    EF.Functions.Like(b.SearchText, isbnPattern, "\\"));
            }
            else
            {
                booksQuery = booksQuery.Where(b => EF.Functions.Like(b.SearchText, pattern, "\\"));
            }
        }

        var totalCount = await booksQuery.CountAsync(ct);

        var offset = ((long)query.Page - 1) * query.PageSize;
        if (offset >= totalCount || offset > int.MaxValue)
        {
            return new PagedResult<BookSummaryDto>
            {
                Items = Array.Empty<BookSummaryDto>(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        var items = await booksQuery
            .OrderBy(b => b.Title)
            .ThenBy(b => b.BookId)
            .Skip((int)offset)
            .Take(query.PageSize)
            .Select(b => new
            {
                b.BookId,
                b.Title,
                b.Isbn,
                AuthorName = b.BookAuthors
                    .OrderBy(ba => ba.AuthorOrder)
                    .Select(ba => ba.Author!.AuthorName)
                    .FirstOrDefault() ?? string.Empty,
                CategoryName = b.Category!.CategoryName,
                b.PublicationYear,
                b.CallNumber,
                b.CoverImageUrl,
                b.TotalCopies,
                b.AvailableCopies,
                b.RatingAverage
            })
            .ToListAsync(ct);

        var dtos = items
            .Select(b => new BookSummaryDto
            {
                BookId = IdConversion.ToContract(b.BookId),
                Title = b.Title,
                Isbn = b.Isbn,
                AuthorName = b.AuthorName,
                CategoryName = b.CategoryName,
                PublishYear = b.PublicationYear,
                CallNumber = b.CallNumber,
                CoverImageUrl = b.CoverImageUrl,
                TotalCopies = b.TotalCopies,
                AvailableCopies = b.AvailableCopies,
                AvailabilityStatus = BookAvailabilityRules.GetStatus(b.AvailableCopies),
                RatingAverage = b.RatingAverage
            })
            .ToArray();

        return new PagedResult<BookSummaryDto>
        {
            Items = dtos,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    private static void ValidateSearchQuery(BookSearchQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (query.CategoryId is <= 0)
            errors[nameof(BookSearchQuery.CategoryId)] = ["Mã thể loại phải là số nguyên dương."];

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors[nameof(BookSearchQuery.Status)] = ["Trạng thái sách không hợp lệ."];

        if (query.PageSize > MaxPageSize)
            errors[nameof(BookSearchQuery.PageSize)] = [$"Số dòng mỗi trang không được vượt quá {MaxPageSize}."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }

    private static bool IsIsbnLikeQuery(string? rawQuery)
    {
        if (string.IsNullOrWhiteSpace(rawQuery))
            return false;

        var trimmed = rawQuery.Trim();
        var hasDigit = false;
        var hasSeparator = false;

        foreach (var ch in trimmed)
        {
            if (char.IsDigit(ch))
            {
                hasDigit = true;
            }
            else if (ch == '-' || char.IsWhiteSpace(ch))
            {
                hasSeparator = true;
            }
            else if (ch is not ('x' or 'X'))
            {
                return false;
            }
        }

        return hasDigit && hasSeparator;
    }
}
