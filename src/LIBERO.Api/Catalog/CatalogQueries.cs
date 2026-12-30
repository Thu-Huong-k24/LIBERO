using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LIBERO.Api.Catalog;

public interface ICatalogQueries
{
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<PagedResult<BookSummaryDto>> SearchBooksAsync(BookSearchQuery query, UserRole callerRole, CancellationToken ct = default);
    Task<BookDetailDto> GetBookByIdAsync(int bookId, UserRole callerRole, int? callerUserId = null, CancellationToken ct = default);
    Task<BookLookupResultDto> LookupBookAsync(BookLookupQuery query, CancellationToken ct = default);
    Task<InventoryStatsDto> GetInventoryStatsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BookCopyDto>> GetBookCopiesAsync(int bookId, CancellationToken ct = default);
}

/// <summary>
/// Đọc danh mục sách cho mọi vai trò (BE-201, BE-202, BE-204, BE-205): thể loại, tìm kiếm, chi tiết, tra cứu ISBN/mã vạch, thống kê kho.
/// Tách khỏi <see cref="BookAdminService"/> (ghi) và <see cref="WishlistService"/> (yêu thích) để mỗi lớp một trách nhiệm.
/// </summary>
public sealed class CatalogQueries(LiberoDbContext db, TimeProvider time) : ICatalogQueries
{
    public const int MaxPageSize = Paging.MaxPageSize;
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

        if (!Paging.TryGetOffset(query.Page, query.PageSize, totalCount, out var offset))
            return Paging.Empty<BookSummaryDto>(query.Page, query.PageSize, totalCount);

        var items = await BookSummaryProjection.ProjectBookSummariesAsync(
            booksQuery
                .OrderBy(b => b.Title)
                .ThenBy(b => b.BookId)
                .Skip(offset)
                .Take(query.PageSize),
            ct);

        return Paging.Of<BookSummaryDto>(items, query.Page, query.PageSize, totalCount);
    }
    public async Task<BookDetailDto> GetBookByIdAsync(
        int bookId, UserRole callerRole, int? callerUserId = null, CancellationToken ct = default)
    {
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        long? readerDbId = callerRole == UserRole.Reader && callerUserId is > 0
            ? IdConversion.ToDb(callerUserId.Value)
            : null;

        // BR-21: sách đã vô hiệu hóa (IsActive = false) bị ẩn với Reader.
        return await LoadBookDetailAsync(
            IdConversion.ToDb(bookId),
            includeInactive: callerRole != UserRole.Reader,
            readerDbId,
            ct);
    }
    public async Task<BookLookupResultDto> LookupBookAsync(BookLookupQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateLookupQuery(query);

        if (!string.IsNullOrWhiteSpace(query.Barcode))
        {
            var trimmedBarcode = query.Barcode.Trim();
            var barcodePattern = TextNormalizer.EscapeLikePattern(trimmedBarcode);
            var copy = await db.BookCopies.AsNoTracking()
                .Where(c => c.Barcode == trimmedBarcode || EF.Functions.ILike(c.Barcode, barcodePattern, "\\"))
                .OrderBy(c => c.Barcode == trimmedBarcode ? 0 : 1)
                .ThenBy(c => c.BookCopyId)
                .FirstOrDefaultAsync(ct)
                ?? throw ApiException.NotFound("Không tìm thấy bản sao với mã vạch này.");

            var detailByBarcode = await LoadBookDetailAsync(copy.BookId, includeInactive: true, ct: ct);
            return new BookLookupResultDto
            {
                Book = detailByBarcode,
                Copy = ToBookCopyDto(copy)
            };
        }

        var trimmedIsbn = query.Isbn!.Trim();
        var normalizedIsbn = TextNormalizer.NormalizeIsbn(trimmedIsbn);
        var isbnPattern = $"%{TextNormalizer.EscapeLikePattern(normalizedIsbn)}%";

        var candidates = await db.Books.AsNoTracking()
            .Where(b => b.Isbn == trimmedIsbn || EF.Functions.Like(b.SearchText, isbnPattern, "\\"))
            .OrderBy(b => b.BookId)
            .Select(b => new { b.BookId, b.Isbn })
            .ToListAsync(ct);

        var matchedBook = candidates.FirstOrDefault(b => TextNormalizer.NormalizeIsbn(b.Isbn) == normalizedIsbn)
            ?? throw ApiException.NotFound("Không tìm thấy đầu sách với ISBN này.");

        var detail = await LoadBookDetailAsync(matchedBook.BookId, includeInactive: true, ct: ct);
        if (!query.ForCheckout)
        {
            return new BookLookupResultDto
            {
                Book = detail,
                Copy = null
            };
        }

        if (!detail.IsActive)
            throw ApiException.Conflict(ApiErrorCodes.BookUnavailable, "Đầu sách đã ngừng lưu thông, hiện không thể cho mượn.");

        var selectedCopy = await SelectCopyForCheckoutAsync(matchedBook.BookId, query.UserCode, ct);
        return new BookLookupResultDto
        {
            Book = detail,
            Copy = ToBookCopyDto(selectedCopy)
        };
    }
    public async Task<InventoryStatsDto> GetInventoryStatsAsync(CancellationToken ct = default)
    {
        // Đếm toàn kho trên book_copies (D-07, D-26, BR-18); riêng AvailableCopies loại trừ đầu sách IsActive = false (BR-21).
        var stats = await db.BookCopies
            .AsNoTracking()
            .Select(c => new
            {
                c.Status,
                c.ConditionStatus,
                BookIsActive = c.Book!.IsActive
            })
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalCopies = g.Count(),
                AvailableCopies = g.Count(c => c.Status == CopyStatus.Available && c.BookIsActive),
                BorrowedOrReservedCopies = g.Count(c => c.Status == CopyStatus.Borrowed || c.Status == CopyStatus.Reserved),
                DamagedCopies = g.Count(c => c.ConditionStatus == CopyCondition.Damaged),
                LostCopies = g.Count(c => c.ConditionStatus == CopyCondition.Lost)
            })
            .SingleOrDefaultAsync(ct);

        return stats is null
            ? new InventoryStatsDto
            {
                TotalCopies = 0,
                AvailableCopies = 0,
                BorrowedOrReservedCopies = 0,
                DamagedCopies = 0,
                LostCopies = 0
            }
            : new InventoryStatsDto
            {
                TotalCopies = stats.TotalCopies,
                AvailableCopies = stats.AvailableCopies,
                BorrowedOrReservedCopies = stats.BorrowedOrReservedCopies,
                DamagedCopies = stats.DamagedCopies,
                LostCopies = stats.LostCopies
            };
    }

    public async Task<IReadOnlyList<BookCopyDto>> GetBookCopiesAsync(int bookId, CancellationToken ct = default)
    {
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbBookId = IdConversion.ToDb(bookId);
        var book = await db.Books.AsNoTracking()
            .Where(b => b.BookId == dbBookId)
            .Select(b => new { b.ShelfLocation })
            .FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var copies = await db.BookCopies.AsNoTracking()
            .Where(c => c.BookId == dbBookId)
            .OrderBy(c => c.BookCopyId)
            .ToListAsync(ct);

        return copies.Select(c => ToBookCopyDto(c, book.ShelfLocation)).ToArray();
    }
    private async Task<BookDetailDto> LoadBookDetailAsync(
        long dbBookId, bool includeInactive, long? readerDbId = null, CancellationToken ct = default)
    {
        var booksQuery = db.Books.AsNoTracking().Where(b => b.BookId == dbBookId);
        if (!includeInactive)
            booksQuery = booksQuery.Where(b => b.IsActive);

        var row = await booksQuery
            .Select(b => new
            {
                b.BookId,
                b.Title,
                b.Isbn,
                AuthorId = b.BookAuthors
                    .OrderBy(ba => ba.AuthorOrder)
                    .ThenBy(ba => ba.AuthorId)
                    .Select(ba => (long?)ba.AuthorId)
                    .FirstOrDefault(),
                AuthorName = b.BookAuthors
                    .OrderBy(ba => ba.AuthorOrder)
                    .ThenBy(ba => ba.AuthorId)
                    .Select(ba => ba.Author!.AuthorName)
                    .FirstOrDefault() ?? string.Empty,
                b.CategoryId,
                CategoryName = b.Category!.CategoryName,
                b.Publisher,
                b.PublicationYear,
                b.Price,
                b.CallNumber,
                b.ShelfLocation,
                b.Summary,
                b.CoverImageUrl,
                b.TotalCopies,
                b.AvailableCopies,
                b.RatingAverage,
                b.IsActive,
                IsWishlisted = readerDbId.HasValue
                    ? (bool?)db.Wishlists.Any(w => w.UserId == readerDbId.Value && w.BookId == b.BookId)
                    : null,
                CanReview = readerDbId.HasValue
                    ? (bool?)(db.Loans.Any(l => l.UserId == readerDbId.Value
                                                && l.Status == LoanStatus.Returned
                                                && l.BookCopy!.BookId == b.BookId)
                              && !db.Reviews.Any(r => r.UserId == readerDbId.Value && r.BookId == b.BookId))
                    : null
            })
            .SingleOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Không tìm thấy đầu sách.");

        return new BookDetailDto
        {
            BookId = IdConversion.ToContract(row.BookId),
            Title = row.Title,
            Isbn = row.Isbn,
            AuthorId = row.AuthorId is { } authorId ? IdConversion.ToContract(authorId) : 0,
            AuthorName = row.AuthorName,
            CategoryId = IdConversion.ToContract(row.CategoryId),
            CategoryName = row.CategoryName,
            PublishYear = row.PublicationYear,
            CallNumber = row.CallNumber,
            CoverImageUrl = row.CoverImageUrl,
            TotalCopies = row.TotalCopies,
            AvailableCopies = row.AvailableCopies,
            AvailabilityStatus = BookAvailabilityRules.GetStatus(row.AvailableCopies),
            RatingAverage = row.RatingAverage,
            Publisher = row.Publisher,
            Price = row.Price,
            ShelfLocation = row.ShelfLocation,
            Description = row.Summary,
            IsActive = row.IsActive,
            IsWishlisted = row.IsWishlisted,
            CanReview = row.CanReview
        };
    }
    private async Task<BookCopy> SelectCopyForCheckoutAsync(long dbBookId, string? userCode, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(userCode))
        {
            var normalizedCode = userCode.Trim().ToLowerInvariant();
            var readerId = await db.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Reader && u.UserCode.ToLower() == normalizedCode)
                .OrderBy(u => u.UserId)
                .Select(u => (long?)u.UserId)
                .FirstOrDefaultAsync(ct);

            if (readerId is { } targetUserId)
            {
                var now = time.GetUtcNow();
                var reservedCopy = await db.Reservations.AsNoTracking()
                    .Where(r => r.BookId == dbBookId
                        && r.UserId == targetUserId
                        && r.Status == ReservationStatus.Confirmed
                        && r.ExpirationDate >= now
                        && r.BookCopy != null
                        && r.BookCopy.Status == CopyStatus.Reserved
                        && (r.BookCopy.ConditionStatus == CopyCondition.Good || r.BookCopy.ConditionStatus == CopyCondition.MinorDamage))
                    .OrderBy(r => r.BookCopyId)
                    .Select(r => r.BookCopy!)
                    .FirstOrDefaultAsync(ct);

                if (reservedCopy is not null)
                    return reservedCopy;
            }
        }

        // D-05: không có bản đặt giữ Confirmed cho đúng độc giả thì chọn bản Available có BookCopyId nhỏ nhất.
        return await db.BookCopies.AsNoTracking()
            .Where(c => c.BookId == dbBookId
                && c.Status == CopyStatus.Available
                && (c.ConditionStatus == CopyCondition.Good || c.ConditionStatus == CopyCondition.MinorDamage))
            .OrderBy(c => c.BookCopyId)
            .FirstOrDefaultAsync(ct)
            ?? throw ApiException.Conflict(ApiErrorCodes.BookUnavailable, "Sách đã hết bản khả dụng hoặc đang được người khác đặt giữ.");
    }
    internal static BookCopyDto ToBookCopyDto(BookCopy copy, string? fallbackShelfLocation = null) => new()
    {
        BookCopyId = IdConversion.ToContract(copy.BookCopyId),
        BookId = IdConversion.ToContract(copy.BookId),
        Barcode = copy.Barcode,
        ConditionStatus = copy.ConditionStatus,
        Status = copy.Status,
        ShelfLocation = FormatCopyLocation(copy.FloorLabel, copy.ShelfLabel)
            ?? (string.IsNullOrWhiteSpace(fallbackShelfLocation) ? null : fallbackShelfLocation.Trim()),
        Notes = copy.Notes
    };

    private static string? FormatCopyLocation(string? floorLabel, string? shelfLabel)
    {
        var floor = string.IsNullOrWhiteSpace(floorLabel) ? null : floorLabel.Trim();
        var shelf = string.IsNullOrWhiteSpace(shelfLabel) ? null : shelfLabel.Trim();
        return (floor, shelf) switch
        {
            (not null, not null) => $"{floor} · {shelf}",
            (not null, null) => floor,
            (null, not null) => shelf,
            _ => null
        };
    }
    private static void ValidateLookupQuery(BookLookupQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var hasIsbn = !string.IsNullOrWhiteSpace(query.Isbn);
        var hasBarcode = !string.IsNullOrWhiteSpace(query.Barcode);

        if (hasIsbn == hasBarcode)
        {
            const string msg = "Chỉ cung cấp một trong hai: Isbn hoặc Barcode.";
            errors[nameof(BookLookupQuery.Isbn)] = [msg];
            errors[nameof(BookLookupQuery.Barcode)] = [msg];
        }

        if (query.ForCheckout && !hasIsbn)
            errors[nameof(BookLookupQuery.ForCheckout)] = ["ForCheckout chỉ dùng cùng Isbn."];

        if (!query.ForCheckout && !string.IsNullOrWhiteSpace(query.UserCode))
            errors[nameof(BookLookupQuery.UserCode)] = ["UserCode chỉ dùng cùng ForCheckout."];

        if (hasIsbn && TextNormalizer.NormalizeIsbn(query.Isbn).Length == 0)
            errors[nameof(BookLookupQuery.Isbn)] = ["ISBN không hợp lệ."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }
    private static void ValidateSearchQuery(BookSearchQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (query.CategoryId is <= 0)
            errors[nameof(BookSearchQuery.CategoryId)] = ["Mã thể loại phải là số nguyên dương."];

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors[nameof(BookSearchQuery.Status)] = ["Trạng thái sách không hợp lệ."];

        Paging.CollectErrors(query, errors);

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
