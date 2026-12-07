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
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LIBERO.Api.Catalog;

public interface ICatalogService
{
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<PagedResult<BookSummaryDto>> SearchBooksAsync(BookSearchQuery query, UserRole callerRole, CancellationToken ct = default);
    Task<BookDetailDto> GetBookByIdAsync(int bookId, UserRole callerRole, CancellationToken ct = default);
    Task<BookDetailDto> CreateBookAsync(CreateBookRequest request, CancellationToken ct = default);
}

/// <summary>
/// Truy vấn và quản lý danh mục sách, thể loại (BE-201, BE-202, BE-203 phần 1).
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

    public async Task<BookDetailDto> GetBookByIdAsync(int bookId, UserRole callerRole, CancellationToken ct = default)
    {
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var booksQuery = db.Books.AsNoTracking().Where(b => b.BookId == IdConversion.ToDb(bookId));

        // BR-21: sách đã vô hiệu hóa (IsActive = false) bị ẩn với Reader.
        if (callerRole == UserRole.Reader)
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
                b.IsActive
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
            IsWishlisted = null, // Chờ BE-207 (Wishlist)
            CanReview = null     // Chờ BE-208 (Reviews)
        };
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
        var existingBarcode = await db.BookCopies.AsNoTracking()
            .Where(c => input.Barcodes.Contains(c.Barcode))
            .OrderBy(c => c.Barcode)
            .Select(c => c.Barcode)
            .FirstOrDefaultAsync(ct);

        if (existingBarcode is not null)
            throw ApiException.Conflict(ApiErrorCodes.DuplicateBarcode, $"Mã vạch '{existingBarcode}' đã tồn tại trong hệ thống.");

        var (categoryId, categoryName) = await FindOrCreateCategoryAsync(input.CategoryName, tx, ct);
        var (authorId, authorName) = await FindOrCreateAuthorAsync(input.AuthorName, ct);

        var now = time.GetUtcNow();
        var acquiredDate = VietnamCalendar.ToLocalDate(now);
        var (floorLabel, shelfLabel) = ParseShelfLocation(input.ShelfLocation);

        var book = new Book
        {
            Title = input.Title,
            Isbn = input.Isbn,
            CategoryId = categoryId,
            Publisher = input.Publisher,
            PublicationYear = input.PublishYear,
            Price = input.Price,
            CallNumber = input.CallNumber,
            ShelfLocation = input.ShelfLocation,
            Summary = input.Description,
            TotalCopies = input.CopyCount,
            AvailableCopies = input.CopyCount,
            RatingAverage = 0m,
            RatingCount = 0,
            IsActive = true,
            SearchText = TextNormalizer.BuildBookSearchText(input.Title, input.Isbn, authorName, input.CallNumber),
            CreatedAt = now,
            UpdatedAt = now
        };
        book.BookAuthors.Add(new BookAuthor { AuthorId = authorId, AuthorOrder = 1 });

        foreach (var barcode in input.Barcodes)
        {
            book.Copies.Add(new BookCopy
            {
                Barcode = barcode,
                ConditionStatus = input.InitialCondition,
                Status = CopyStatus.Available,
                FloorLabel = floorLabel,
                ShelfLabel = shelfLabel,
                AcquiredAt = acquiredDate,
                CreatedAt = now
            });
        }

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

        return new BookDetailDto
        {
            BookId = contractBookId,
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
    }

    private sealed record ValidatedCreateBook(
        string Title,
        string Isbn,
        string AuthorName,
        string CategoryName,
        string? Publisher,
        short? PublishYear,
        decimal Price,
        string? CallNumber,
        string? ShelfLocation,
        string? Description,
        int CopyCount,
        IReadOnlyList<string> Barcodes,
        CopyCondition InitialCondition);

    private static ValidatedCreateBook ValidateCreateRequest(CreateBookRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var title = request.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
            errors[nameof(CreateBookRequest.Title)] = ["Nhập tên sách."];
        else if (title.Length > ValidationLimits.BookTitleMaxLength)
            errors[nameof(CreateBookRequest.Title)] = [$"Tối đa {ValidationLimits.BookTitleMaxLength} ký tự."];

        var authorName = request.AuthorName?.Trim() ?? string.Empty;
        if (authorName.Length == 0)
            errors[nameof(CreateBookRequest.AuthorName)] = ["Nhập tác giả."];
        else if (authorName.Length > ValidationLimits.AuthorNameMaxLength)
            errors[nameof(CreateBookRequest.AuthorName)] = [$"Tối đa {ValidationLimits.AuthorNameMaxLength} ký tự."];

        var categoryName = request.CategoryName?.Trim() ?? string.Empty;
        if (categoryName.Length == 0)
            errors[nameof(CreateBookRequest.CategoryName)] = ["Nhập thể loại."];
        else if (categoryName.Length > ValidationLimits.CategoryNameMaxLength)
            errors[nameof(CreateBookRequest.CategoryName)] = [$"Tối đa {ValidationLimits.CategoryNameMaxLength} ký tự."];

        var isbn = request.Isbn?.Trim() ?? string.Empty;
        if (isbn.Length == 0)
            errors[nameof(CreateBookRequest.Isbn)] = ["Nhập ISBN."];
        else if (isbn.Length > ValidationLimits.IsbnMaxLength)
            errors[nameof(CreateBookRequest.Isbn)] = [$"Tối đa {ValidationLimits.IsbnMaxLength} ký tự."];
        else if (TextNormalizer.NormalizeIsbn(isbn).Length == 0)
            errors[nameof(CreateBookRequest.Isbn)] = ["ISBN không hợp lệ."];

        var publisher = NormalizeOptional(request.Publisher);
        if (publisher is { Length: > ValidationLimits.PublisherMaxLength })
            errors[nameof(CreateBookRequest.Publisher)] = [$"Tối đa {ValidationLimits.PublisherMaxLength} ký tự."];

        short? publishYear = null;
        if (request.PublishYear is { } rawYear)
        {
            if (rawYear is < 1000 or > 2200)
                errors[nameof(CreateBookRequest.PublishYear)] = ["Năm xuất bản phải từ 1000 đến 2200."];
            else
                publishYear = (short)rawYear;
        }

        if (request.Price < 0m || request.Price > 9_999_999_999.99m)
            errors[nameof(CreateBookRequest.Price)] = ["Giá sách phải từ 0 đến 9.999.999.999,99 ₫."];

        var callNumber = NormalizeOptional(request.CallNumber);
        if (callNumber is { Length: > ValidationLimits.CallNumberMaxLength })
            errors[nameof(CreateBookRequest.CallNumber)] = [$"Tối đa {ValidationLimits.CallNumberMaxLength} ký tự."];

        var shelfLocation = NormalizeOptional(request.ShelfLocation);
        if (shelfLocation is { Length: > ValidationLimits.ShelfLocationMaxLength })
            errors[nameof(CreateBookRequest.ShelfLocation)] = [$"Tối đa {ValidationLimits.ShelfLocationMaxLength} ký tự."];

        var description = NormalizeOptional(request.Description);

        var copyCountValid = request.CopyCount is >= 1 and <= BarcodeSequence.MaxCount;
        if (!copyCountValid)
            errors[nameof(CreateBookRequest.CopyCount)] = [BarcodeSequence.CountOutOfRangeMessage];

        if (!Enum.IsDefined(request.InitialCondition)
            || request.InitialCondition is not (CopyCondition.Good or CopyCondition.MinorDamage))
        {
            errors[nameof(CreateBookRequest.InitialCondition)] = ["Tình trạng ban đầu chỉ nhận Good hoặc MinorDamage."];
        }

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

        return new ValidatedCreateBook(
            title, isbn, authorName, categoryName, publisher, publishYear,
            request.Price, callNumber, shelfLocation, description,
            request.CopyCount, barcodes, request.InitialCondition);
    }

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
            db.ChangeTracker.Clear();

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
