using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using LIBERO.Contracts.Common;
using LIBERO.Models;
using LIBERO.Services.Data;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookCopyDto = LIBERO.Contracts.Books.BookCopyDto;
using BookDetailDto = LIBERO.Contracts.Books.BookDetailDto;
using BookLookupResultDto = LIBERO.Contracts.Books.BookLookupResultDto;
using BookSummaryDto = LIBERO.Contracts.Books.BookSummaryDto;
using CategoryDto = LIBERO.Contracts.Books.CategoryDto;
using ContractCopyCondition = LIBERO.Contracts.Books.CopyCondition;
using ContractCopyStatus = LIBERO.Contracts.Books.CopyStatus;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using CreateBookRequest = LIBERO.Contracts.Books.CreateBookRequest;
using DashboardDto = LIBERO.Contracts.Dashboard.DashboardDto;
using InventoryStatsDto = LIBERO.Contracts.Books.InventoryStatsDto;
using UiPagedBooks = LIBERO.Models.PagedResult<LIBERO.Models.Book>;
using UpdateBookCopyRequest = LIBERO.Contracts.Books.UpdateBookCopyRequest;
using UpdateBookRequest = LIBERO.Contracts.Books.UpdateBookRequest;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="IBookService"/> gọi <c>LIBERO.Api</c>.
/// FE-201/FE-203/BE-307: nối tìm kiếm/lọc phân trang (<c>GET /api/books/search</c>), thể loại (<c>GET /api/categories</c>),
/// chi tiết (<c>GET /api/books/{id}</c>), tra cứu ISBN/Barcode (<c>GET /api/books/lookup</c>), thêm sách (<c>POST /api/books</c>),
/// sửa sách / nhập thêm bản sao (<c>PUT /api/books/{id}</c>), thống kê tồn kho (<c>GET /api/books/inventory/stats</c>),
/// danh sách và cập nhật bản sao lẻ (<c>GET /api/books/{id}/copies</c>, <c>PUT /api/books/copies/{barcode}</c>, SYS-DF06),
/// sách sắp hết kho và sách mới nhập trên dashboard (<c>GET /api/dashboard</c>, BE-307).
/// </summary>
public sealed class ApiBookService(
    ApiClient api,
    IBookService? fallback = null,
    TimeProvider? timeProvider = null) : IBookService
{
    public const int MaxPageSize = 100;
    public const string InvalidDashboardResponseMessage = "Máy chủ trả về dữ liệu dashboard không hợp lệ. Vui lòng thử lại.";
    private static readonly TimeSpan CategoryCacheTtl = TimeSpan.FromMinutes(5);

    private readonly ApiClient _api = api ?? throw new ArgumentNullException(nameof(api));
    private readonly IBookService? _unusedFallback = fallback;
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private volatile CategoryCache? _categoryCache;

    private sealed record CategoryCache(
        IReadOnlyList<string> Names,
        IReadOnlyDictionary<string, int> ExactIds,
        IReadOnlyDictionary<string, int> NormalizedIds,
        DateTimeOffset ExpiresAtUtc);

    public async Task<ServiceResult<UiPagedBooks>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Max(1, query.PageSize);

        var (categoryId, categoryFound, categoryFailure) = await ResolveCategoryIdAsync(query.Category, cancellationToken);
        if (categoryFailure is not null)
            return categoryFailure.ToServiceResult<UiPagedBooks>();
        if (!categoryFound)
            return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(Array.Empty<Book>(), 0, 1, pageSize));

        if (pageSize > MaxPageSize)
            return await FetchLargePageAsync(query, categoryId, page, pageSize, cancellationToken);

        var result = await _api.GetAsync<ContractPagedBooks>(BuildSearchPath(query, categoryId, page, pageSize), cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<UiPagedBooks>();

        var payload = result.Value!;
        if (payload.TotalCount == 0)
            return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(Array.Empty<Book>(), 0, 1, payload.PageSize));

        var pageCount = Math.Max(1, (int)Math.Ceiling(payload.TotalCount / (double)payload.PageSize));
        if (payload.Items.Count == 0 && page > pageCount)
        {
            var clampedResult = await _api.GetAsync<ContractPagedBooks>(
                BuildSearchPath(query, categoryId, pageCount, pageSize), cancellationToken);
            if (!clampedResult.IsSuccess)
                return clampedResult.Failure!.ToServiceResult<UiPagedBooks>();

            payload = clampedResult.Value!;
        }

        var items = payload.Items.Select(MapBook).ToList();
        return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(items, payload.TotalCount, payload.Page, payload.PageSize));
    }

    public async Task<ServiceResult<IReadOnlyList<string>>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var (cache, failure) = await FetchCategoriesAsync(cancellationToken);
        if (failure is not null)
            return failure.ToServiceResult<IReadOnlyList<string>>();

        return ServiceResult<IReadOnlyList<string>>.Ok(cache!.Names);
    }

    public async Task<ServiceResult<Book?>> GetBookAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var bookId))
            return ServiceResult<Book?>.Fail("Mã sách không hợp lệ.");

        var result = await _api.GetAsync<BookDetailDto>($"api/books/{bookId.ToString(CultureInfo.InvariantCulture)}", cancellationToken);
        if (result.IsSuccess)
            return ServiceResult<Book?>.Ok(MapBook(result.Value!));

        // D-33: không tìm thấy (404) là thành công với Value = null để BookDetailViewModel hiện trạng thái NotFound.
        if (result.Failure!.Kind == ApiFailureKind.NotFound)
            return ServiceResult<Book?>.Ok(null);

        return result.Failure.ToServiceResult<Book?>();
    }

    /// <summary>
    /// Thống kê tồn kho tổng hợp cho màn Quản lý sách (<c>GET /api/books/inventory/stats</c>, CONTRACT_MAPPING #50, D-07).
    /// <see cref="InventoryStatsDto"/> không chứa tổng số đầu sách nên đọc thêm <c>TotalCount</c> từ
    /// <c>GET /api/books/search?page=1&amp;pageSize=1</c> mà không làm thay đổi hợp đồng hay ViewModel.
    /// </summary>
    public async Task<ServiceResult<BookStockSummary>> GetStockSummaryAsync(CancellationToken cancellationToken = default)
    {
        var statsResult = await _api.GetAsync<InventoryStatsDto>("api/books/inventory/stats", cancellationToken);
        if (!statsResult.IsSuccess)
            return statsResult.Failure!.ToServiceResult<BookStockSummary>();

        var titlesResult = await _api.GetAsync<ContractPagedBooks>("api/books/search?page=1&pageSize=1", cancellationToken);
        if (!titlesResult.IsSuccess)
            return titlesResult.Failure!.ToServiceResult<BookStockSummary>();

        var stats = statsResult.Value!;
        return ServiceResult<BookStockSummary>.Ok(new BookStockSummary(
            TotalTitles: titlesResult.Value!.TotalCount,
            TotalCopies: stats.TotalCopies,
            AvailableCopies: stats.AvailableCopies,
            BorrowedCopies: stats.BorrowedOrReservedCopies,
            ReservedCopies: 0,
            UnavailableCopies: stats.DamagedCopies + stats.LostCopies));
    }

    public async Task<ServiceResult<Book?>> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            return ServiceResult<Book?>.Ok(null);

        var result = await _api.GetAsync<BookLookupResultDto>(
            $"api/books/lookup?isbn={Uri.EscapeDataString(code.Trim())}", cancellationToken);
        if (result.IsSuccess)
            return ServiceResult<Book?>.Ok(MapBook(result.Value!.Book));

        // Chuỗi không chuẩn hóa được thành ISBN bị server từ chối (400): với người dùng đó là "chưa có sách này", không phải lỗi.
        if (result.Failure!.Kind is ApiFailureKind.NotFound or ApiFailureKind.Validation)
            return ServiceResult<Book?>.Ok(null);

        return result.Failure.ToServiceResult<Book?>();
    }

    public async Task<ServiceResult<IReadOnlyList<Book>>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default)
    {
        var result = await _api.GetAsync<DashboardDto>("api/dashboard", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<IReadOnlyList<Book>>();

        var dto = result.Value;
        if (dto is null || dto.Role != ContractRole.Librarian || dto.Librarian?.LowStockBooks is null)
            return ServiceResult<IReadOnlyList<Book>>.Fail(InvalidDashboardResponseMessage);

        var books = dto.Librarian.LowStockBooks
            .Select(MapBook)
            .Where(b => b.AvailableCopies <= maxAvailable)
            .ToList();
        return ServiceResult<IReadOnlyList<Book>>.Ok(books);
    }

    public async Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (string.IsNullOrWhiteSpace(draft.StartBarcode))
            return ServiceResult<Book>.Fail("Nhập mã vạch bắt đầu để sinh mã bản sao.");

        var request = new CreateBookRequest
        {
            Title = draft.Title?.Trim() ?? string.Empty,
            AuthorName = draft.Author?.Trim() ?? string.Empty,
            Isbn = draft.Isbn?.Trim() ?? string.Empty,
            CategoryName = draft.Category?.Trim() ?? string.Empty,
            Publisher = OptionalText(draft.Publisher),
            PublishYear = draft.Year > 0 ? draft.Year : null,
            Price = draft.Price,
            CallNumber = OptionalText(draft.CallNumber),
            ShelfLocation = OptionalText(draft.Shelf),
            Description = OptionalText(draft.Description),
            CopyCount = draft.Copies,
            StartBarcode = draft.StartBarcode.Trim(),
            InitialCondition = ContractCopyCondition.Good
        };

        var result = await _api.PostAsync<BookDetailDto>("api/books", request, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<Book>();

        _categoryCache = null;
        var book = MapBook(result.Value!);
        return ServiceResult<Book>.Ok(book, $"Đã thêm sách mới “{book.Title}” ({draft.Copies} bản sao).");
    }

    public async Task<ServiceResult<Book>> UpdateBookAsync(string bookId, BookDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<Book>.Fail("Mã sách không hợp lệ.");

        if (draft.Copies > 0 && string.IsNullOrWhiteSpace(draft.StartBarcode))
            return ServiceResult<Book>.Fail("Nhập mã vạch bắt đầu cho các bản sao nhập thêm.");

        // PUT ghi đè IsActive nên phải mang trạng thái hiện tại sang: biểu mẫu sửa không có công tắc ẩn/hiện, gán cứng true
        // sẽ âm thầm đưa sách đang bị ẩn (BR-21) trở lại tra cứu của độc giả.
        var route = $"api/books/{apiBookId.ToString(CultureInfo.InvariantCulture)}";
        var current = await _api.GetAsync<BookDetailDto>(route, cancellationToken);
        if (!current.IsSuccess)
        {
            return current.Failure!.Kind == ApiFailureKind.NotFound
                ? ServiceResult<Book>.Fail("Không tìm thấy sách.")
                : current.Failure.ToServiceResult<Book>();
        }

        var request = new UpdateBookRequest
        {
            Title = draft.Title?.Trim() ?? string.Empty,
            AuthorName = draft.Author?.Trim() ?? string.Empty,
            CategoryName = draft.Category?.Trim() ?? string.Empty,
            Publisher = OptionalText(draft.Publisher),
            PublishYear = draft.Year > 0 ? draft.Year : null,
            Price = draft.Price,
            CallNumber = OptionalText(draft.CallNumber),
            ShelfLocation = OptionalText(draft.Shelf),
            Description = OptionalText(draft.Description),
            IsActive = current.Value!.IsActive,
            AdditionalCopies = draft.Copies,
            StartBarcode = draft.Copies > 0 ? draft.StartBarcode!.Trim() : null,
            InitialCondition = ContractCopyCondition.Good
        };

        var result = await _api.PutAsync<BookDetailDto>(route, request, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<Book>();

        _categoryCache = null;
        var book = MapBook(result.Value!);
        var message = draft.Copies > 0
            ? $"Đã cập nhật “{book.Title}” và nhập thêm {draft.Copies} bản sao."
            : $"Đã cập nhật “{book.Title}”.";
        return ServiceResult<Book>.Ok(book, message);
    }

    public async Task<ServiceResult<Book>> UploadCoverAsync(string bookId, string filePath, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<Book>.Fail("Mã sách không hợp lệ.");

        if (string.IsNullOrWhiteSpace(filePath))
            return ServiceResult<Book>.Fail("Vui lòng chọn tệp ảnh bìa.");

        var normalizedPath = filePath.Trim();
        if (!File.Exists(normalizedPath))
            return ServiceResult<Book>.Fail("Không tìm thấy tệp ảnh bìa đã chọn.");

        var mediaType = Path.GetExtension(normalizedPath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
        if (mediaType is null)
            return ServiceResult<Book>.Fail("Chỉ chấp nhận ảnh định dạng JPG, PNG hoặc WEBP.");

        long length;
        try
        {
            length = new FileInfo(normalizedPath).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult<Book>.Fail("Không đọc được tệp ảnh bìa đã chọn.");
        }

        if (length == 0)
            return ServiceResult<Book>.Fail("Tệp ảnh bìa rỗng.");
        if (length > ValidationLimits.CoverImageMaxBytes)
            return ServiceResult<Book>.Fail("Ảnh vượt quá 5 MB.");

        // Mở luồng tệp ngay trước khi gửi để xác nhận quyền đọc tệp trước khi đi qua HttpClient.
        FileStream stream;
        try
        {
            stream = new FileStream(normalizedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult<Book>.Fail("Không đọc được tệp ảnh bìa đã chọn.");
        }

        await using var _ = stream;

        var fileName = Path.GetFileName(normalizedPath);
        var result = await _api.PostMultipartAsync<BookDetailDto>(
            $"api/books/{apiBookId.ToString(CultureInfo.InvariantCulture)}/cover",
            () =>
            {
                var form = new MultipartFormDataContent();
                var fileContent = new StreamContent(stream);
                fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);
                form.Add(fileContent, "file", fileName);
                return form;
            },
            cancellationToken);

        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<Book>();

        var book = MapBook(result.Value!);
        return ServiceResult<Book>.Ok(book, $"Đã cập nhật ảnh bìa cho “{book.Title}”.");
    }

    public Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default)
        => AddCopiesAsync(bookId, copies, startBarcode: null, cancellationToken);

    public async Task<ServiceResult<Book>> AddCopiesAsync(
        string bookId,
        int copies,
        string? startBarcode,
        CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<Book>.Fail("Mã sách không hợp lệ.");

        if (copies < 1)
            return ServiceResult<Book>.Fail("Số bản nhập phải từ 1 trở lên.");

        if (string.IsNullOrWhiteSpace(startBarcode))
            return ServiceResult<Book>.Fail("Nhập mã vạch bắt đầu cho các bản sao nhập thêm.");

        var route = $"api/books/{apiBookId.ToString(CultureInfo.InvariantCulture)}";
        var current = await _api.GetAsync<BookDetailDto>(route, cancellationToken);
        if (!current.IsSuccess)
        {
            return current.Failure!.Kind == ApiFailureKind.NotFound
                ? ServiceResult<Book>.Fail("Không tìm thấy sách.")
                : current.Failure.ToServiceResult<Book>();
        }

        var detail = current.Value!;
        var request = new UpdateBookRequest
        {
            Title = detail.Title,
            AuthorName = detail.AuthorName,
            CategoryName = detail.CategoryName,
            Publisher = detail.Publisher,
            PublishYear = detail.PublishYear,
            Price = detail.Price,
            CallNumber = detail.CallNumber,
            ShelfLocation = detail.ShelfLocation,
            Description = detail.Description,
            IsActive = detail.IsActive,
            AdditionalCopies = copies,
            StartBarcode = startBarcode.Trim(),
            InitialCondition = ContractCopyCondition.Good
        };

        var updated = await _api.PutAsync<BookDetailDto>(route, request, cancellationToken);
        if (!updated.IsSuccess)
            return updated.Failure!.ToServiceResult<Book>();

        var book = MapBook(updated.Value!);
        return ServiceResult<Book>.Ok(book, $"Đã thêm {copies} bản sao cho “{book.Title}”.");
    }

    public async Task<ServiceResult<IReadOnlyList<BookCopy>>> GetCopiesAsync(string bookId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<IReadOnlyList<BookCopy>>.Fail("Mã sách không hợp lệ.");

        var result = await _api.GetAsync<BookCopyDto[]>(
            $"api/books/{apiBookId.ToString(CultureInfo.InvariantCulture)}/copies", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<IReadOnlyList<BookCopy>>();

        var copies = (result.Value ?? Array.Empty<BookCopyDto>())
            .Select(dto => MapCopy(dto))
            .ToList();
        return ServiceResult<IReadOnlyList<BookCopy>>.Ok(copies);
    }

    public async Task<ServiceResult<ScannedCopy?>> FindCopyAsync(string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return ServiceResult<ScannedCopy?>.Ok(null);

        var result = await _api.GetAsync<BookLookupResultDto>(
            $"api/books/lookup?barcode={Uri.EscapeDataString(barcode.Trim())}", cancellationToken);
        if (result.IsSuccess)
        {
            var payload = result.Value!;
            if (payload.Copy is null)
                return ServiceResult<ScannedCopy?>.Ok(null);

            var book = MapBook(payload.Book);
            var copy = MapCopy(payload.Copy, payload.Book.ShelfLocation);
            return ServiceResult<ScannedCopy?>.Ok(new ScannedCopy(copy, book));
        }

        if (result.Failure!.Kind == ApiFailureKind.NotFound)
            return ServiceResult<ScannedCopy?>.Ok(null);

        return result.Failure.ToServiceResult<ScannedCopy?>();
    }

    public async Task<ServiceResult<BookCopy>> SetCopyConditionAsync(string barcode, CopyCondition condition, string note, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return ServiceResult<BookCopy>.Fail("Mã vạch bản sao không hợp lệ.");

        if (condition != CopyCondition.Good && string.IsNullOrWhiteSpace(note))
            return ServiceResult<BookCopy>.Fail("Nhập lý do khi ghi nhận bản sao hỏng hoặc mất.");

        var request = new UpdateBookCopyRequest
        {
            ConditionStatus = MapCopyCondition(condition),
            Notes = (note ?? string.Empty).Trim()
        };
        var result = await _api.PutAsync<BookCopyDto>(
            $"api/books/copies/{Uri.EscapeDataString(barcode.Trim())}", request, cancellationToken);
        if (!result.IsSuccess)
            return WithCopyFieldMessage(result.Failure!);

        var message = condition == CopyCondition.Good
            ? "Đã đưa bản sao trở lại kho."
            : "Đã chuyển bản sao sang Không khả dụng.";
        return ServiceResult<BookCopy>.Ok(MapCopy(result.Value!), message);
    }

    public async Task<ServiceResult<BookCopy>> UpdateCopyAsync(string barcode, string location, string note, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return ServiceResult<BookCopy>.Fail("Mã vạch bản sao không hợp lệ.");

        if (string.IsNullOrWhiteSpace(location))
            return ServiceResult<BookCopy>.Fail("Nhập vị trí lưu trữ.");

        var request = new UpdateBookCopyRequest
        {
            ShelfLocation = location.Trim(),
            Notes = (note ?? string.Empty).Trim()
        };
        var result = await _api.PutAsync<BookCopyDto>(
            $"api/books/copies/{Uri.EscapeDataString(barcode.Trim())}", request, cancellationToken);
        if (!result.IsSuccess)
            return WithCopyFieldMessage(result.Failure!);

        return ServiceResult<BookCopy>.Ok(MapCopy(result.Value!), "Đã cập nhật bản sao.");
    }

    private static ServiceResult<BookCopy> WithCopyFieldMessage(ApiFailure failure)
    {
        var first = failure.FieldErrors?.Values.SelectMany(v => v).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
        return first is null
            ? failure.ToServiceResult<BookCopy>()
            : (failure with { Message = first }).ToServiceResult<BookCopy>();
    }

    public async Task<ServiceResult<IReadOnlyList<Book>>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default)
    {
        if (count <= 0)
            return ServiceResult<IReadOnlyList<Book>>.Ok(Array.Empty<Book>());

        var result = await _api.GetAsync<DashboardDto>("api/dashboard", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<IReadOnlyList<Book>>();

        var dto = result.Value;
        if (dto is null || dto.Role != ContractRole.Reader || dto.Reader?.NewArrivals is null)
            return ServiceResult<IReadOnlyList<Book>>.Fail(InvalidDashboardResponseMessage);

        var books = dto.Reader.NewArrivals
            .Take(count)
            .Select(MapBook)
            .ToList();
        return ServiceResult<IReadOnlyList<Book>>.Ok(books);
    }

    private async Task<ServiceResult<UiPagedBooks>> FetchLargePageAsync(
        BookQuery query, int? categoryId, int requestedPage, int requestedPageSize, CancellationToken ct, bool allowClamp = true)
    {
        var startOffset = ((long)requestedPage - 1) * requestedPageSize;
        var serverPage = startOffset > int.MaxValue ? int.MaxValue : (int)(startOffset / MaxPageSize) + 1;
        var skipInFirst = (int)(startOffset % MaxPageSize);

        var firstResult = await _api.GetAsync<ContractPagedBooks>(
            BuildSearchPath(query, categoryId, serverPage, MaxPageSize), ct);
        if (!firstResult.IsSuccess)
            return firstResult.Failure!.ToServiceResult<UiPagedBooks>();

        var firstPayload = firstResult.Value!;
        if (firstPayload.TotalCount == 0)
            return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(Array.Empty<Book>(), 0, 1, requestedPageSize));

        var totalPages = Math.Max(1, (int)Math.Ceiling(firstPayload.TotalCount / (double)requestedPageSize));
        if (allowClamp && requestedPage > totalPages)
            return await FetchLargePageAsync(query, categoryId, totalPages, requestedPageSize, ct, allowClamp: false);

        var collected = new List<Book>();
        AppendSlice(collected, firstPayload.Items, skipInFirst, requestedPageSize);

        var remainingTotal = Math.Max(0L, firstPayload.TotalCount - startOffset);
        var targetCount = (int)Math.Min(requestedPageSize, remainingTotal);

        var currentServerPage = serverPage + 1;
        var lastCount = firstPayload.Items.Count;
        while (collected.Count < targetCount && lastCount > 0)
        {
            var nextResult = await _api.GetAsync<ContractPagedBooks>(
                BuildSearchPath(query, categoryId, currentServerPage, MaxPageSize), ct);
            if (!nextResult.IsSuccess)
                return nextResult.Failure!.ToServiceResult<UiPagedBooks>();

            var nextPayload = nextResult.Value!;
            lastCount = nextPayload.Items.Count;
            AppendSlice(collected, nextPayload.Items, 0, targetCount - collected.Count);
            currentServerPage++;
        }

        return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(collected, firstPayload.TotalCount, requestedPage, requestedPageSize));
    }

    private void AppendSlice(List<Book> target, IReadOnlyList<BookSummaryDto> source, int skip, int take)
    {
        for (var i = skip; i < source.Count && take > 0; i++)
        {
            target.Add(MapBook(source[i]));
            take--;
        }
    }

    private async Task<(int? CategoryId, bool Found, ApiFailure? Failure)> ResolveCategoryIdAsync(string? rawCategory, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawCategory))
            return (null, true, null);

        var cache = _categoryCache;
        var now = _time.GetUtcNow();
        if (cache is not null && now < cache.ExpiresAtUtc && TryLookupCategory(cache, rawCategory, out var cachedId))
            return (cachedId, true, null);

        var (freshCache, failure) = await FetchCategoriesAsync(ct);
        if (failure is not null)
            return (null, false, failure);

        return TryLookupCategory(freshCache!, rawCategory, out var freshId)
            ? (freshId, true, null)
            : (null, false, null);
    }

    private static bool TryLookupCategory(CategoryCache cache, string rawCategory, out int categoryId)
        => cache.ExactIds.TryGetValue(rawCategory, out categoryId)
            || cache.NormalizedIds.TryGetValue(rawCategory.Trim(), out categoryId);

    private async Task<(CategoryCache? Cache, ApiFailure? Failure)> FetchCategoriesAsync(CancellationToken ct)
    {
        var result = await _api.GetAsync<CategoryDto[]>("api/categories", ct);
        if (!result.IsSuccess)
            return (null, result.Failure);

        var dtos = result.Value!;
        var exactIds = new Dictionary<string, int>(dtos.Length, StringComparer.Ordinal);
        var normalizedIds = new Dictionary<string, int>(dtos.Length, StringComparer.OrdinalIgnoreCase);
        var names = new List<string>(dtos.Length);

        foreach (var dto in dtos)
        {
            exactIds.TryAdd(dto.CategoryName, dto.CategoryId);
            if (normalizedIds.TryAdd(dto.CategoryName.Trim(), dto.CategoryId))
                names.Add(dto.CategoryName);
        }

        var cache = new CategoryCache(names, exactIds, normalizedIds, _time.GetUtcNow() + CategoryCacheTtl);
        _categoryCache = cache;
        return (cache, null);
    }

    private static string BuildSearchPath(BookQuery query, int? categoryId, int page, int pageSize)
    {
        var parameters = new List<string>(5);
        if (!string.IsNullOrWhiteSpace(query.Keyword))
            parameters.Add($"query={Uri.EscapeDataString(query.Keyword.Trim())}");
        if (categoryId.HasValue)
            parameters.Add($"categoryId={categoryId.Value.ToString(CultureInfo.InvariantCulture)}");
        if (query.Status.HasValue)
            parameters.Add($"status={MapStatus(query.Status.Value)}");

        parameters.Add($"page={page.ToString(CultureInfo.InvariantCulture)}");
        parameters.Add($"pageSize={pageSize.ToString(CultureInfo.InvariantCulture)}");
        return "api/books/search?" + string.Join('&', parameters);
    }

    private Book MapBook(BookSummaryDto dto) => new()
    {
        Id = ApiIds.ToUi(dto.BookId),
        Title = dto.Title,
        Isbn = dto.Isbn,
        Author = dto.AuthorName,
        Category = dto.CategoryName,
        Year = dto.PublishYear ?? 0,
        CallNumber = dto.CallNumber ?? string.Empty,
        CoverImagePath = ResolveCoverUrl(dto.CoverImageUrl),
        TotalCopies = dto.TotalCopies,
        AvailableCopies = dto.AvailableCopies,
        StockStatus = MapStatus(dto.AvailabilityStatus),
        Rating = (double)dto.RatingAverage
    };

    private string? ResolveCoverUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
            return null;

        var trimmed = rawUrl.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
            return trimmed;

        if (_api.BaseAddress is { } baseUri && Uri.TryCreate(baseUri, trimmed, out var resolved))
            return resolved.AbsoluteUri;

        return trimmed;
    }

    private Book MapBook(BookDetailDto dto)
    {
        var book = MapBook((BookSummaryDto)dto);
        book.Publisher = dto.Publisher ?? string.Empty;
        book.Price = dto.Price;
        book.Shelf = dto.ShelfLocation ?? string.Empty;
        book.Description = dto.Description ?? string.Empty;
        book.CanReview = dto.CanReview;
        return book;
    }

    private static BookCopy MapCopy(BookCopyDto dto, string? shelfLocation = null) => new()
    {
        Barcode = dto.Barcode,
        BookId = ApiIds.ToUi(dto.BookId),
        Status = MapCopyStatus(dto.Status),
        Condition = MapCopyCondition(dto.ConditionStatus),
        Location = !string.IsNullOrWhiteSpace(dto.ShelfLocation) ? dto.ShelfLocation : (shelfLocation ?? string.Empty),
        Note = dto.Notes ?? string.Empty
    };

    private static ContractCopyCondition MapCopyCondition(CopyCondition condition) => condition switch
    {
        CopyCondition.Good => ContractCopyCondition.Good,
        CopyCondition.Damaged => ContractCopyCondition.Damaged,
        CopyCondition.Lost => ContractCopyCondition.Lost,
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, null)
    };

    private static CopyStatus MapCopyStatus(ContractCopyStatus status) => status switch
    {
        ContractCopyStatus.Available => CopyStatus.Available,
        ContractCopyStatus.Borrowed => CopyStatus.Borrowed,
        ContractCopyStatus.Reserved => CopyStatus.Reserved,
        ContractCopyStatus.Withdrawn => CopyStatus.Unavailable,
        _ => CopyStatus.Unavailable
    };

    private static CopyCondition MapCopyCondition(ContractCopyCondition condition) => condition switch
    {
        ContractCopyCondition.Good or ContractCopyCondition.MinorDamage => CopyCondition.Good,
        ContractCopyCondition.Damaged => CopyCondition.Damaged,
        ContractCopyCondition.Lost => CopyCondition.Lost,
        _ => CopyCondition.Damaged
    };

    private static string? OptionalText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static BookAvailabilityStatus MapStatus(StockStatus status) => status switch
    {
        StockStatus.Available => BookAvailabilityStatus.Available,
        StockStatus.Limited => BookAvailabilityStatus.Limited,
        StockStatus.Unavailable => BookAvailabilityStatus.Unavailable,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private static StockStatus MapStatus(BookAvailabilityStatus status) => status switch
    {
        BookAvailabilityStatus.Available => StockStatus.Available,
        BookAvailabilityStatus.Limited => StockStatus.Limited,
        BookAvailabilityStatus.Unavailable => StockStatus.Unavailable,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}
