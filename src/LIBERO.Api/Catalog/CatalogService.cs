using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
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

public interface ICatalogService
{
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<PagedResult<BookSummaryDto>> SearchBooksAsync(BookSearchQuery query, UserRole callerRole, CancellationToken ct = default);
    Task<BookDetailDto> GetBookByIdAsync(int bookId, UserRole callerRole, int? callerUserId = null, CancellationToken ct = default);
    Task<BookLookupResultDto> LookupBookAsync(BookLookupQuery query, CancellationToken ct = default);
    Task<InventoryStatsDto> GetInventoryStatsAsync(CancellationToken ct = default);
    Task<BookDetailDto> CreateBookAsync(CreateBookRequest request, CancellationToken ct = default);
    Task<BookDetailDto> UpdateBookAsync(int bookId, UpdateBookRequest request, CancellationToken ct = default);
    Task AddToWishlistAsync(int readerId, int bookId, CancellationToken ct = default);
    Task RemoveFromWishlistAsync(int readerId, int bookId, CancellationToken ct = default);
    Task<PagedResult<BookSummaryDto>> GetWishlistAsync(int readerId, PagedQuery query, CancellationToken ct = default);
}

/// <summary>
/// Truy vấn và quản lý danh mục sách, thể loại (BE-201, BE-202, BE-203, BE-204, BE-205).
/// </summary>
public sealed class CatalogService(LiberoDbContext db, IAuditLogWriter audit, TimeProvider time) : ICatalogService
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

        var items = await ProjectBookSummariesAsync(
            booksQuery
                .OrderBy(b => b.Title)
                .ThenBy(b => b.BookId)
                .Skip((int)offset)
                .Take(query.PageSize),
            ct);

        return new PagedResult<BookSummaryDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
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

        var items = await ProjectBookSummariesAsync(
            baseQuery
                .OrderByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Book.BookId)
                .Skip((int)offset)
                .Take(query.PageSize)
                .Select(x => x.Book),
            ct);

        return new PagedResult<BookSummaryDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    private async Task<BookSummaryDto[]> ProjectBookSummariesAsync(IQueryable<Book> booksQuery, CancellationToken ct)
    {
        var items = await booksQuery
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

        return items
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
            CanReview = null     // Chờ BE-208 (Reviews)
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

    private static BookCopyDto ToBookCopyDto(BookCopy copy) => new()
    {
        BookCopyId = IdConversion.ToContract(copy.BookCopyId),
        BookId = IdConversion.ToContract(copy.BookId),
        Barcode = copy.Barcode,
        ConditionStatus = copy.ConditionStatus,
        Status = copy.Status
    };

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

    public async Task<BookDetailDto> CreateBookAsync(CreateBookRequest request, CancellationToken ct = default)
    {
        var input = ValidateCreateRequest(request);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // BR-20: chặn ISBN trùng (không phân biệt dấu gạch/khoảng trắng/hoa thường).
        var normalizedIsbn = TextNormalizer.NormalizeIsbn(input.Isbn);
        var isbnPattern = $"%{TextNormalizer.EscapeLikePattern(normalizedIsbn)}%";
        var candidateIsbns = await db.Books.AsNoTracking()
            .Where(b => b.Isbn == input.Isbn || EF.Functions.Like(b.SearchText, isbnPattern, "\\"))
            .Select(b => b.Isbn)
            .ToListAsync(ct);

        if (candidateIsbns.Any(existing => TextNormalizer.NormalizeIsbn(existing) == normalizedIsbn))
            throw ApiException.Conflict(ApiErrorCodes.DuplicateIsbn, "ISBN đã tồn tại trong hệ thống.");

        // BR-19: kiểm tra toàn bộ dãy mã vạch trước khi tạo bất kỳ bản sao nào.
        await EnsureNoDuplicateBarcodesAsync(input.Barcodes, ct);

        var (categoryId, categoryName) = await FindOrCreateCategoryAsync(input.Base.CategoryName, tx, ct);
        var (authorId, authorName) = await FindOrCreateAuthorAsync(input.Base.AuthorName, ct);

        var now = time.GetUtcNow();
        var book = new Book
        {
            Title = input.Base.Title,
            Isbn = input.Isbn,
            CategoryId = categoryId,
            Publisher = input.Base.Publisher,
            PublicationYear = input.Base.PublishYear,
            Price = input.Base.Price,
            CallNumber = input.Base.CallNumber,
            ShelfLocation = input.Base.ShelfLocation,
            Summary = input.Base.Description,
            TotalCopies = input.CopyCount,
            AvailableCopies = input.CopyCount,
            RatingAverage = 0m,
            RatingCount = 0,
            IsActive = true,
            SearchText = TextNormalizer.BuildBookSearchText(input.Base.Title, input.Isbn, authorName, input.Base.CallNumber),
            CreatedAt = now,
            UpdatedAt = now
        };
        book.BookAuthors.Add(new BookAuthor { AuthorId = authorId, AuthorOrder = 1 });
        AddBookCopies(book, input.Barcodes, input.InitialCondition, input.Base.ShelfLocation, now);

        db.Books.Add(book);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "uq_books_isbn"))
        {
            throw ApiException.Conflict(ApiErrorCodes.DuplicateIsbn, "ISBN đã tồn tại trong hệ thống.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "uq_book_copies_barcode"))
        {
            throw ApiException.Conflict(ApiErrorCodes.DuplicateBarcode, "Một hoặc nhiều mã vạch trong dãy đã tồn tại trong hệ thống.");
        }

        var contractBookId = IdConversion.ToContract(book.BookId);
        var contractCategoryId = IdConversion.ToContract(categoryId);
        var contractAuthorId = IdConversion.ToContract(authorId);

        // BR-36: ghi Audit trong cùng transaction với thao tác tạo sách và bản sao.
        audit.Add(new AuditEntry(
            AuditActions.BookCreated,
            EntityType: "Book",
            EntityId: contractBookId.ToString(CultureInfo.InvariantCulture),
            Details: new
            {
                after = new
                {
                    isbn = book.Isbn,
                    title = book.Title,
                    categoryId = contractCategoryId,
                    authorId = contractAuthorId,
                    copyCount = input.CopyCount,
                    startBarcode = input.Barcodes[0],
                    endBarcode = input.Barcodes[^1],
                    initialCondition = input.InitialCondition.ToString()
                },
                note = $"Nhập kho {input.CopyCount} bản sao ({input.Barcodes[0]} - {input.Barcodes[^1]})."
            }));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToBookDetailDto(book, contractAuthorId, authorName, contractCategoryId, categoryName);
    }

    public async Task<BookDetailDto> UpdateBookAsync(int bookId, UpdateBookRequest request, CancellationToken ct = default)
    {
        var input = ValidateUpdateRequest(request);
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var dbBookId = IdConversion.ToDb(bookId);
        // BR-38: khóa hàng books để tuần tự hóa các cập nhật và nhập thêm bản sao đồng thời.
        var book = (await db.LockBooksAsync([dbBookId], ct)).SingleOrDefault()
            ?? throw ApiException.NotFound("Không tìm thấy đầu sách.");

        if (input.Barcodes.Count > 0)
            await EnsureNoDuplicateBarcodesAsync(input.Barcodes, ct);

        var (categoryId, categoryName) = await FindOrCreateCategoryAsync(input.Base.CategoryName, tx, ct);
        var (authorId, authorName) = await FindOrCreateAuthorAsync(input.Base.AuthorName, ct);

        var bookAuthors = await db.BookAuthors
            .Where(ba => ba.BookId == book.BookId)
            .OrderBy(ba => ba.AuthorOrder)
            .ThenBy(ba => ba.AuthorId)
            .ToListAsync(ct);

        var currentPrimary = bookAuthors.FirstOrDefault(ba => ba.AuthorOrder == 1) ?? bookAuthors.FirstOrDefault();
        var previousAuthorId = currentPrimary?.AuthorId;

        var beforeSnapshot = new
        {
            title = book.Title,
            categoryId = IdConversion.ToContract(book.CategoryId),
            authorId = previousAuthorId is { } prevA ? IdConversion.ToContract(prevA) : 0,
            publisher = book.Publisher,
            publishYear = book.PublicationYear,
            price = book.Price,
            callNumber = book.CallNumber,
            shelfLocation = book.ShelfLocation,
            description = book.Summary,
            isActive = book.IsActive
        };
        var previousTotalCopies = book.TotalCopies;
        var previousAvailableCopies = book.AvailableCopies;

        var metadataChanged =
            book.Title != input.Base.Title
            || book.CategoryId != categoryId
            || previousAuthorId != authorId
            || book.Publisher != input.Base.Publisher
            || book.PublicationYear != input.Base.PublishYear
            || book.Price != input.Base.Price
            || book.CallNumber != input.Base.CallNumber
            || book.ShelfLocation != input.Base.ShelfLocation
            || book.Summary != input.Base.Description
            || book.IsActive != input.IsActive;

        var now = time.GetUtcNow();
        book.Title = input.Base.Title;
        book.CategoryId = categoryId;
        book.Publisher = input.Base.Publisher;
        book.PublicationYear = input.Base.PublishYear;
        book.Price = input.Base.Price;
        book.CallNumber = input.Base.CallNumber;
        book.ShelfLocation = input.Base.ShelfLocation;
        book.Summary = input.Base.Description;
        book.IsActive = input.IsActive;
        book.SearchText = TextNormalizer.BuildBookSearchText(input.Base.Title, book.Isbn, authorName, input.Base.CallNumber);
        book.UpdatedAt = now;

        if (currentPrimary is not null && currentPrimary.AuthorId != authorId)
        {
            db.BookAuthors.Remove(currentPrimary);
            // Lưu xóa trước khi chèn/đẩy AuthorOrder = 1 để tránh đụng ràng buộc uq_book_authors_order.
            await db.SaveChangesAsync(ct);

            var existingTarget = bookAuthors.FirstOrDefault(ba => ba.AuthorId == authorId);
            if (existingTarget is not null)
                existingTarget.AuthorOrder = 1;
            else
                db.BookAuthors.Add(new BookAuthor { BookId = book.BookId, AuthorId = authorId, AuthorOrder = 1 });
        }
        else if (currentPrimary is null)
        {
            db.BookAuthors.Add(new BookAuthor { BookId = book.BookId, AuthorId = authorId, AuthorOrder = 1 });
        }
        else if (currentPrimary.AuthorOrder != 1)
        {
            currentPrimary.AuthorOrder = 1;
        }

        if (input.Barcodes.Count > 0)
        {
            AddBookCopies(book, input.Barcodes, input.InitialCondition, input.Base.ShelfLocation, now);
            book.TotalCopies += input.Barcodes.Count;
            book.AvailableCopies += input.Barcodes.Count;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "uq_book_copies_barcode"))
        {
            throw ApiException.Conflict(ApiErrorCodes.DuplicateBarcode, "Một hoặc nhiều mã vạch trong dãy đã tồn tại trong hệ thống.");
        }

        var contractBookId = IdConversion.ToContract(book.BookId);
        var contractCategoryId = IdConversion.ToContract(categoryId);
        var contractAuthorId = IdConversion.ToContract(authorId);
        var entityId = contractBookId.ToString(CultureInfo.InvariantCulture);

        // BR-36: ghi Audit khi thông tin sách thật sự đổi, và/hoặc khi nhập thêm bản sao, trong cùng transaction.
        if (metadataChanged)
        {
            audit.Add(new AuditEntry(
                AuditActions.BookUpdated,
                EntityType: "Book",
                EntityId: entityId,
                Details: new
                {
                    before = beforeSnapshot,
                    after = new
                    {
                        title = book.Title,
                        categoryId = contractCategoryId,
                        authorId = contractAuthorId,
                        publisher = book.Publisher,
                        publishYear = book.PublicationYear,
                        price = book.Price,
                        callNumber = book.CallNumber,
                        shelfLocation = book.ShelfLocation,
                        description = book.Summary,
                        isActive = book.IsActive
                    },
                    note = beforeSnapshot.isActive && !book.IsActive
                        ? "Vô hiệu hóa đầu sách."
                        : "Cập nhật thông tin đầu sách."
                }));
        }

        if (input.Barcodes.Count > 0)
        {
            audit.Add(new AuditEntry(
                AuditActions.StockAdded,
                EntityType: "Book",
                EntityId: entityId,
                Details: new
                {
                    before = new { totalCopies = previousTotalCopies, availableCopies = previousAvailableCopies },
                    after = new
                    {
                        totalCopies = book.TotalCopies,
                        availableCopies = book.AvailableCopies,
                        addedCount = input.Barcodes.Count,
                        startBarcode = input.Barcodes[0],
                        endBarcode = input.Barcodes[^1],
                        initialCondition = input.InitialCondition.ToString()
                    },
                    note = $"Nhập thêm {input.Barcodes.Count} bản sao ({input.Barcodes[0]} - {input.Barcodes[^1]})."
                }));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToBookDetailDto(book, contractAuthorId, authorName, contractCategoryId, categoryName);
    }

    private sealed record ValidatedBookWriteBase(
        string Title,
        string AuthorName,
        string CategoryName,
        string? Publisher,
        short? PublishYear,
        decimal Price,
        string? CallNumber,
        string? ShelfLocation,
        string? Description);

    private sealed record ValidatedCreateBook(
        ValidatedBookWriteBase Base,
        string Isbn,
        int CopyCount,
        IReadOnlyList<string> Barcodes,
        CopyCondition InitialCondition);

    private sealed record ValidatedUpdateBook(
        ValidatedBookWriteBase Base,
        bool IsActive,
        int AdditionalCopies,
        IReadOnlyList<string> Barcodes,
        CopyCondition InitialCondition);

    private static ValidatedCreateBook ValidateCreateRequest(CreateBookRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var baseFields = ValidateWriteBase(request, errors);

        var isbn = request.Isbn?.Trim() ?? string.Empty;
        if (isbn.Length == 0)
            errors[nameof(CreateBookRequest.Isbn)] = ["Nhập ISBN."];
        else if (isbn.Length > ValidationLimits.IsbnMaxLength)
            errors[nameof(CreateBookRequest.Isbn)] = [$"Tối đa {ValidationLimits.IsbnMaxLength} ký tự."];
        else if (TextNormalizer.NormalizeIsbn(isbn).Length == 0)
            errors[nameof(CreateBookRequest.Isbn)] = ["ISBN không hợp lệ."];

        var copyCountValid = request.CopyCount is >= 1 and <= BarcodeSequence.MaxCount;
        if (!copyCountValid)
            errors[nameof(CreateBookRequest.CopyCount)] = [BarcodeSequence.CountOutOfRangeMessage];

        ValidateInitialCondition(request.InitialCondition, errors);

        IReadOnlyList<string> barcodes = Array.Empty<string>();
        if (copyCountValid)
        {
            if (!BarcodeSequence.TryGenerate(request.StartBarcode, request.CopyCount, ValidationLimits.BarcodeMaxLength, out barcodes, out var barcodeError))
                errors[nameof(CreateBookRequest.StartBarcode)] = [barcodeError!];
        }
        else if (string.IsNullOrWhiteSpace(request.StartBarcode))
        {
            errors[nameof(CreateBookRequest.StartBarcode)] = ["Nhập mã vạch bắt đầu."];
        }

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return new ValidatedCreateBook(baseFields, isbn, request.CopyCount, barcodes, request.InitialCondition);
    }

    private static ValidatedUpdateBook ValidateUpdateRequest(UpdateBookRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var baseFields = ValidateWriteBase(request, errors);

        var additionalValid = request.AdditionalCopies is >= 0 and <= BarcodeSequence.MaxCount;
        if (!additionalValid)
            errors[nameof(UpdateBookRequest.AdditionalCopies)] = [$"Số bản nhập thêm phải từ 0 đến {BarcodeSequence.MaxCount}."];

        IReadOnlyList<string> barcodes = Array.Empty<string>();
        if (additionalValid && request.AdditionalCopies > 0)
        {
            // Tình trạng ban đầu chỉ có nghĩa khi thật sự nhập thêm bản sao; không thêm thì bỏ qua trường này.
            ValidateInitialCondition(request.InitialCondition, errors);

            if (!BarcodeSequence.TryGenerate(request.StartBarcode, request.AdditionalCopies, ValidationLimits.BarcodeMaxLength, out barcodes, out var barcodeError))
                errors[nameof(UpdateBookRequest.StartBarcode)] = [barcodeError!];
        }

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return new ValidatedUpdateBook(baseFields, request.IsActive, request.AdditionalCopies, barcodes, request.InitialCondition);
    }

    private static ValidatedBookWriteBase ValidateWriteBase(BookWriteRequestBase request, Dictionary<string, string[]> errors)
    {
        var title = request.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
            errors[nameof(BookWriteRequestBase.Title)] = ["Nhập tên sách."];
        else if (title.Length > ValidationLimits.BookTitleMaxLength)
            errors[nameof(BookWriteRequestBase.Title)] = [$"Tối đa {ValidationLimits.BookTitleMaxLength} ký tự."];

        var authorName = request.AuthorName?.Trim() ?? string.Empty;
        if (authorName.Length == 0)
            errors[nameof(BookWriteRequestBase.AuthorName)] = ["Nhập tác giả."];
        else if (authorName.Length > ValidationLimits.AuthorNameMaxLength)
            errors[nameof(BookWriteRequestBase.AuthorName)] = [$"Tối đa {ValidationLimits.AuthorNameMaxLength} ký tự."];

        var categoryName = request.CategoryName?.Trim() ?? string.Empty;
        if (categoryName.Length == 0)
            errors[nameof(BookWriteRequestBase.CategoryName)] = ["Nhập thể loại."];
        else if (categoryName.Length > ValidationLimits.CategoryNameMaxLength)
            errors[nameof(BookWriteRequestBase.CategoryName)] = [$"Tối đa {ValidationLimits.CategoryNameMaxLength} ký tự."];

        var publisher = NormalizeOptional(request.Publisher);
        if (publisher is { Length: > ValidationLimits.PublisherMaxLength })
            errors[nameof(BookWriteRequestBase.Publisher)] = [$"Tối đa {ValidationLimits.PublisherMaxLength} ký tự."];

        short? publishYear = null;
        if (request.PublishYear is { } rawYear)
        {
            if (rawYear is < 1000 or > 2200)
                errors[nameof(BookWriteRequestBase.PublishYear)] = ["Năm xuất bản phải từ 1000 đến 2200."];
            else
                publishYear = (short)rawYear;
        }

        if (request.Price < 0m || request.Price > 9_999_999_999.99m)
            errors[nameof(BookWriteRequestBase.Price)] = ["Giá sách phải từ 0 đến 9.999.999.999,99 ₫."];

        var callNumber = NormalizeOptional(request.CallNumber);
        if (callNumber is { Length: > ValidationLimits.CallNumberMaxLength })
            errors[nameof(BookWriteRequestBase.CallNumber)] = [$"Tối đa {ValidationLimits.CallNumberMaxLength} ký tự."];

        var shelfLocation = NormalizeOptional(request.ShelfLocation);
        if (shelfLocation is { Length: > ValidationLimits.ShelfLocationMaxLength })
            errors[nameof(BookWriteRequestBase.ShelfLocation)] = [$"Tối đa {ValidationLimits.ShelfLocationMaxLength} ký tự."];

        var description = NormalizeOptional(request.Description);

        return new ValidatedBookWriteBase(
            title, authorName, categoryName, publisher, publishYear,
            request.Price, callNumber, shelfLocation, description);
    }

    private static void ValidateInitialCondition(CopyCondition initialCondition, Dictionary<string, string[]> errors)
    {
        if (!Enum.IsDefined(initialCondition)
            || initialCondition is not (CopyCondition.Good or CopyCondition.MinorDamage))
        {
            errors[nameof(CreateBookRequest.InitialCondition)] = ["Tình trạng ban đầu chỉ nhận Good hoặc MinorDamage."];
        }
    }

    private async Task EnsureNoDuplicateBarcodesAsync(IReadOnlyList<string> barcodes, CancellationToken ct)
    {
        var existingBarcode = await db.BookCopies.AsNoTracking()
            .Where(c => barcodes.Contains(c.Barcode))
            .OrderBy(c => c.Barcode)
            .Select(c => c.Barcode)
            .FirstOrDefaultAsync(ct);

        if (existingBarcode is not null)
            throw ApiException.Conflict(ApiErrorCodes.DuplicateBarcode, $"Mã vạch '{existingBarcode}' đã tồn tại trong hệ thống.");
    }

    private void AddBookCopies(Book book, IReadOnlyList<string> barcodes, CopyCondition initialCondition, string? shelfLocation, DateTimeOffset now)
    {
        var acquiredDate = VietnamCalendar.ToLocalDate(now);
        var (floorLabel, shelfLabel) = ParseShelfLocation(shelfLocation);

        foreach (var barcode in barcodes)
        {
            var copy = new BookCopy
            {
                Barcode = barcode,
                ConditionStatus = initialCondition,
                Status = CopyStatus.Available,
                FloorLabel = floorLabel,
                ShelfLabel = shelfLabel,
                AcquiredAt = acquiredDate,
                CreatedAt = now
            };
            if (book.BookId > 0)
            {
                copy.BookId = book.BookId;
                db.BookCopies.Add(copy);
            }
            else
            {
                book.Copies.Add(copy);
            }
        }
    }

    private static BookDetailDto ToBookDetailDto(
        Book book,
        int contractAuthorId,
        string authorName,
        int contractCategoryId,
        string categoryName) => new()
    {
        BookId = IdConversion.ToContract(book.BookId),
        Title = book.Title,
        Isbn = book.Isbn,
        AuthorId = contractAuthorId,
        AuthorName = authorName,
        CategoryId = contractCategoryId,
        CategoryName = categoryName,
        PublishYear = book.PublicationYear,
        CallNumber = book.CallNumber,
        CoverImageUrl = book.CoverImageUrl,
        TotalCopies = book.TotalCopies,
        AvailableCopies = book.AvailableCopies,
        AvailabilityStatus = BookAvailabilityRules.GetStatus(book.AvailableCopies),
        RatingAverage = book.RatingAverage,
        Publisher = book.Publisher,
        Price = book.Price,
        ShelfLocation = book.ShelfLocation,
        Description = book.Summary,
        IsActive = book.IsActive,
        IsWishlisted = null,
        CanReview = null
    };

    private async Task<(long CategoryId, string CategoryName)> FindOrCreateCategoryAsync(
        string categoryName, IDbContextTransaction tx, CancellationToken ct)
    {
        var normalized = TextNormalizer.Normalize(categoryName);
        var lockKey = AdvisoryLockKey("category:" + normalized);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);

        var existing = await LoadMatchingCategoryAsync(normalized, ct);
        if (existing is not null)
            return existing.Value;

        const string savepoint = "before_create_category";
        await tx.CreateSavepointAsync(savepoint, ct);

        var created = new Category { CategoryName = categoryName, IsActive = true };
        db.Categories.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.ReleaseSavepointAsync(savepoint, ct);
            return (created.CategoryId, created.CategoryName);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "uq_categories_name_lower"))
        {
            await tx.RollbackToSavepointAsync(savepoint, ct);
            db.Entry(created).State = EntityState.Detached;

            var winner = await LoadMatchingCategoryAsync(normalized, ct);
            if (winner is not null)
                return winner.Value;
            throw;
        }
    }

    private async Task<(long CategoryId, string CategoryName)?> LoadMatchingCategoryAsync(string normalized, CancellationToken ct)
    {
        var rows = await db.Categories.AsNoTracking()
            .OrderBy(c => c.CategoryId)
            .Select(c => new { c.CategoryId, c.CategoryName })
            .ToListAsync(ct);

        var matched = rows.FirstOrDefault(c => TextNormalizer.Normalize(c.CategoryName) == normalized);
        return matched is null ? null : (matched.CategoryId, matched.CategoryName);
    }

    private async Task<(long AuthorId, string AuthorName)> FindOrCreateAuthorAsync(string authorName, CancellationToken ct)
    {
        var normalized = TextNormalizer.Normalize(authorName);
        var lockKey = AdvisoryLockKey("author:" + normalized);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);

        var rows = await db.Authors.AsNoTracking()
            .OrderBy(a => a.AuthorId)
            .Select(a => new { a.AuthorId, a.AuthorName })
            .ToListAsync(ct);

        var matched = rows.FirstOrDefault(a => TextNormalizer.Normalize(a.AuthorName) == normalized);
        if (matched is not null)
            return (matched.AuthorId, matched.AuthorName);

        var created = new Author { AuthorName = authorName };
        db.Authors.Add(created);
        await db.SaveChangesAsync(ct);
        return (created.AuthorId, created.AuthorName);
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static (string? FloorLabel, string? ShelfLabel) ParseShelfLocation(string? shelfLocation)
    {
        if (string.IsNullOrWhiteSpace(shelfLocation))
            return (null, null);

        var parts = shelfLocation.Split('·', 2, StringSplitOptions.TrimEntries);
        if (parts.Length == 2)
        {
            var floor = parts[0].Length == 0 ? null : parts[0][..Math.Min(parts[0].Length, 30)];
            var shelf = parts[1].Length == 0 ? null : parts[1][..Math.Min(parts[1].Length, 50)];
            return (floor, shelf);
        }

        var single = shelfLocation.Trim();
        return (null, single[..Math.Min(single.Length, 50)]);
    }

    private static long AdvisoryLockKey(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return BinaryPrimitives.ReadInt64LittleEndian(hash);
    }

    private static bool IsUniqueViolation(DbUpdateException ex, string constraintName)
        => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
            && string.Equals(pg.ConstraintName, constraintName, StringComparison.Ordinal);

    private static void ValidateSearchQuery(BookSearchQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (query.CategoryId is <= 0)
            errors[nameof(BookSearchQuery.CategoryId)] = ["Mã thể loại phải là số nguyên dương."];

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors[nameof(BookSearchQuery.Status)] = ["Trạng thái sách không hợp lệ."];

        CollectPagingErrors(query, errors);

        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }

    private static void ValidatePaging(PagedQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        CollectPagingErrors(query, errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }

    private static void CollectPagingErrors(PagedQuery query, Dictionary<string, string[]> errors)
    {
        if (query.Page < 1)
            errors[nameof(PagedQuery.Page)] = ["Số trang phải từ 1."];
        if (query.PageSize < 1 || query.PageSize > MaxPageSize)
            errors[nameof(PagedQuery.PageSize)] = [$"Số dòng mỗi trang phải từ 1 đến {MaxPageSize}."];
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
