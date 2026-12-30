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

public interface IBookAdminService
{
    Task<BookDetailDto> CreateBookAsync(CreateBookRequest request, CancellationToken ct = default);
    Task<BookDetailDto> UpdateBookAsync(int bookId, UpdateBookRequest request, CancellationToken ct = default);
    Task<BookDetailDto> UploadCoverAsync(int bookId, IFormFile? file, CancellationToken ct = default);
    Task<BookCopyDto> UpdateBookCopyAsync(string barcode, UpdateBookCopyRequest request, CancellationToken ct = default);
}

/// <summary>Thủ thư thêm/sửa đầu sách, nhập bản sao và tải ảnh bìa (BE-203, BE-210, CONTRACT_MAPPING #16, #17, #52, BR-19…BR-23, BR-36).</summary>
public sealed class BookAdminService(
    LiberoDbContext db,
    IAuditLogWriter audit,
    IBookCoverStorage coverStorage,
    TimeProvider time) : IBookAdminService
{
    public async Task<BookDetailDto> CreateBookAsync(CreateBookRequest request, CancellationToken ct = default)
    {
        var input = ValidateCreateRequest(request, MaxPublishYear);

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
        var input = ValidateUpdateRequest(request, MaxPublishYear);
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

    public async Task<BookDetailDto> UploadCoverAsync(int bookId, IFormFile? file, CancellationToken ct = default)
    {
        var image = await coverStorage.ReadAndValidateAsync(file, ct);
        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var dbBookId = IdConversion.ToDb(bookId);
        var book = (await db.LockBooksAsync([dbBookId], ct)).SingleOrDefault()
            ?? throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var categoryName = await db.Categories.AsNoTracking()
            .Where(c => c.CategoryId == book.CategoryId)
            .Select(c => c.CategoryName)
            .SingleAsync(ct);

        var primaryAuthor = await db.BookAuthors.AsNoTracking()
            .Where(ba => ba.BookId == book.BookId)
            .OrderBy(ba => ba.AuthorOrder)
            .ThenBy(ba => ba.AuthorId)
            .Select(ba => new { ba.AuthorId, AuthorName = ba.Author!.AuthorName })
            .FirstOrDefaultAsync(ct);

        var contractBookId = IdConversion.ToContract(book.BookId);
        var contractCategoryId = IdConversion.ToContract(book.CategoryId);
        var contractAuthorId = primaryAuthor is not null ? IdConversion.ToContract(primaryAuthor.AuthorId) : 0;
        var authorName = primaryAuthor?.AuthorName ?? string.Empty;

        var previousCoverUrl = book.CoverImageUrl;
        var newCoverUrl = await coverStorage.SaveAsync(contractBookId, image, ct);

        try
        {
            book.CoverImageUrl = newCoverUrl;
            book.UpdatedAt = time.GetUtcNow();

            // BR-36: ghi Audit cập nhật ảnh bìa trong cùng transaction.
            audit.Add(new AuditEntry(
                AuditActions.BookUpdated,
                EntityType: "Book",
                EntityId: contractBookId.ToString(CultureInfo.InvariantCulture),
                Details: new
                {
                    before = new { coverImageUrl = previousCoverUrl },
                    after = new { coverImageUrl = newCoverUrl },
                    note = "Cập nhật ảnh bìa sách."
                }));

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            coverStorage.TryDeleteByUrl(newCoverUrl);
            throw;
        }

        coverStorage.TryDeleteByUrl(previousCoverUrl);
        return ToBookDetailDto(book, contractAuthorId, authorName, contractCategoryId, categoryName);
    }

    public async Task<BookCopyDto> UpdateBookCopyAsync(string barcode, UpdateBookCopyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (trimmedBarcode, normalizedLocation, normalizedNotes) = ValidateUpdateCopyRequest(barcode, request);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var barcodePattern = TextNormalizer.EscapeLikePattern(trimmedBarcode);
        var copyId = await db.BookCopies.AsNoTracking()
            .Where(c => c.Barcode == trimmedBarcode || EF.Functions.ILike(c.Barcode, barcodePattern, "\\"))
            .OrderBy(c => c.Barcode == trimmedBarcode ? 0 : 1)
            .ThenBy(c => c.BookCopyId)
            .Select(c => (long?)c.BookCopyId)
            .FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Không tìm thấy bản sao với mã vạch này.");

        // BR-38: khóa bản sao trước, rồi mới khóa đầu sách.
        var copy = (await db.LockBookCopiesAsync([copyId], ct)).Single();
        var book = (await db.LockBooksAsync([copy.BookId], ct)).Single();

        var beforeSnapshot = new
        {
            conditionStatus = copy.ConditionStatus.ToString(),
            status = copy.Status.ToString(),
            floorLabel = copy.FloorLabel,
            shelfLabel = copy.ShelfLabel,
            notes = copy.Notes,
            availableCopies = book.AvailableCopies
        };

        var changed = false;
        if (request.ConditionStatus is { } nextCondition)
        {
            if (copy.Status is CopyStatus.Borrowed or CopyStatus.Reserved)
            {
                throw ApiException.Conflict(
                    ApiErrorCodes.CopyNotAvailable,
                    copy.Status == CopyStatus.Borrowed
                        ? "Bản sao đang được mượn. Hãy xử lý khi độc giả trả sách."
                        : "Bản sao đang giữ cho đơn đặt giữ. Hãy hủy/từ chối đơn trước.");
            }

            var nextStatus = nextCondition is CopyCondition.Damaged or CopyCondition.Lost
                ? CopyStatus.Withdrawn
                : CopyStatus.Available;

            if (copy.Status == CopyStatus.Available && nextStatus != CopyStatus.Available)
                book.AvailableCopies--;
            else if (copy.Status != CopyStatus.Available && nextStatus == CopyStatus.Available)
                book.AvailableCopies++;

            if (copy.ConditionStatus != nextCondition || copy.Status != nextStatus)
                changed = true;

            copy.ConditionStatus = nextCondition;
            copy.Status = nextStatus;
        }

        if (request.ShelfLocation is not null)
        {
            var (floorLabel, shelfLabel) = ParseShelfLocation(normalizedLocation);
            if (copy.FloorLabel != floorLabel || copy.ShelfLabel != shelfLabel)
                changed = true;
            copy.FloorLabel = floorLabel;
            copy.ShelfLabel = shelfLabel;
        }

        if (request.Notes is not null)
        {
            if (copy.Notes != normalizedNotes)
                changed = true;
            copy.Notes = normalizedNotes;
        }

        if (changed)
        {
            book.UpdatedAt = time.GetUtcNow();
            // BR-36: ghi Audit cập nhật bản sao trong cùng transaction.
            audit.Add(new AuditEntry(
                AuditActions.CopyUpdated,
                EntityType: "BookCopy",
                EntityId: copy.Barcode,
                Details: new
                {
                    before = beforeSnapshot,
                    after = new
                    {
                        conditionStatus = copy.ConditionStatus.ToString(),
                        status = copy.Status.ToString(),
                        floorLabel = copy.FloorLabel,
                        shelfLabel = copy.ShelfLabel,
                        notes = copy.Notes,
                        availableCopies = book.AvailableCopies
                    },
                    note = request.ConditionStatus is { } cond
                        ? (cond is CopyCondition.Damaged or CopyCondition.Lost ? $"Ghi nhận bản sao {cond}." : "Khôi phục bản sao về kho.")
                        : "Cập nhật vị trí/ghi chú bản sao."
                }));

            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return CatalogQueries.ToBookCopyDto(copy, book.ShelfLocation);
    }

    private static (string Barcode, string? ShelfLocation, string? Notes) ValidateUpdateCopyRequest(
        string barcode, UpdateBookCopyRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var trimmedBarcode = barcode?.Trim() ?? string.Empty;
        if (trimmedBarcode.Length == 0)
            errors["Barcode"] = ["Nhập mã vạch bản sao."];

        if (request.ConditionStatus is null && request.ShelfLocation is null)
            errors["Request"] = ["Cần cung cấp tình trạng hoặc vị trí lưu trữ để cập nhật."];

        if (request.ConditionStatus is { } cond)
        {
            if (!Enum.IsDefined(cond))
                errors[nameof(UpdateBookCopyRequest.ConditionStatus)] = ["Tình trạng bản sao không hợp lệ."];
            else if (cond is CopyCondition.Damaged or CopyCondition.Lost && string.IsNullOrWhiteSpace(request.Notes))
                errors[nameof(UpdateBookCopyRequest.Notes)] = ["Nhập lý do khi ghi nhận bản sao hỏng hoặc mất."];
        }

        string? normalizedLocation = null;
        if (request.ShelfLocation is not null)
        {
            normalizedLocation = request.ShelfLocation.Trim();
            if (normalizedLocation.Length == 0)
                errors[nameof(UpdateBookCopyRequest.ShelfLocation)] = ["Nhập vị trí lưu trữ."];
            else if (normalizedLocation.Length > ValidationLimits.ShelfLocationMaxLength)
                errors[nameof(UpdateBookCopyRequest.ShelfLocation)] = [$"Tối đa {ValidationLimits.ShelfLocationMaxLength} ký tự."];
        }

        var normalizedNotes = NormalizeOptional(request.Notes);
        if (normalizedNotes is { Length: > ValidationLimits.CopyNotesMaxLength })
            errors[nameof(UpdateBookCopyRequest.Notes)] = [$"Tối đa {ValidationLimits.CopyNotesMaxLength} ký tự."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (trimmedBarcode, normalizedLocation, normalizedNotes);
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
    /// <summary>Năm xuất bản tối đa: năm sau, tính theo lịch Việt Nam (khớp form WPF).</summary>
    private int MaxPublishYear => VietnamCalendar.ToLocalDate(time.GetUtcNow()).Year + 1;

    /// <summary>BR-20, DR-03: ISBN-10 (ký tự cuối có thể là X) hoặc ISBN-13, bỏ qua gạch nối và khoảng trắng.</summary>
    private static bool IsIsbnFormat(string isbn)
    {
        var compact = isbn.Replace("-", string.Empty).Replace(" ", string.Empty);
        return compact.Length switch
        {
            13 => compact.All(char.IsAsciiDigit),
            10 => compact[..9].All(char.IsAsciiDigit) && (char.IsAsciiDigit(compact[9]) || compact[9] is 'X' or 'x'),
            _ => false
        };
    }

    private static ValidatedCreateBook ValidateCreateRequest(CreateBookRequest request, int maxPublishYear)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var baseFields = ValidateWriteBase(request, errors, maxPublishYear);

        var isbn = request.Isbn?.Trim() ?? string.Empty;
        if (isbn.Length == 0)
            errors[nameof(CreateBookRequest.Isbn)] = ["Nhập ISBN."];
        else if (isbn.Length > ValidationLimits.IsbnMaxLength)
            errors[nameof(CreateBookRequest.Isbn)] = [$"Tối đa {ValidationLimits.IsbnMaxLength} ký tự."];
        else if (!IsIsbnFormat(isbn))
            errors[nameof(CreateBookRequest.Isbn)] = ["ISBN phải gồm 10 hoặc 13 chữ số."];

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
    private static ValidatedUpdateBook ValidateUpdateRequest(UpdateBookRequest request, int maxPublishYear)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var baseFields = ValidateWriteBase(request, errors, maxPublishYear);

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
    private static ValidatedBookWriteBase ValidateWriteBase(
        BookWriteRequestBase request, Dictionary<string, string[]> errors, int maxPublishYear)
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
            if (rawYear < 1000 || rawYear > maxPublishYear)
                errors[nameof(BookWriteRequestBase.PublishYear)] = [$"Năm xuất bản phải từ 1000 đến {maxPublishYear}."];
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
}
