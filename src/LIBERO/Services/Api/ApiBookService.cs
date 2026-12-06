using System.Globalization;
using LIBERO.Models;
using LIBERO.Services.Data;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookDetailDto = LIBERO.Contracts.Books.BookDetailDto;
using BookSummaryDto = LIBERO.Contracts.Books.BookSummaryDto;
using CategoryDto = LIBERO.Contracts.Books.CategoryDto;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;
using UiPagedBooks = LIBERO.Models.PagedResult<LIBERO.Models.Book>;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="IBookService"/> gọi <c>LIBERO.Api</c>.
/// FE-201: triển khai tìm kiếm/lọc phân trang (<c>GET /api/books/search</c>), thể loại (<c>GET /api/categories</c>)
/// và chi tiết sách (<c>GET /api/books/{id}</c>); các phương thức quản lý kho/bản sao chưa có endpoint backend (BE-203..205)
/// tạm ủy quyền cho <paramref name="fallback"/> (<see cref="MockBookService"/>) để các màn hình khác không hỏng khi bật cờ <c>Api:UseCatalog</c>.
/// </summary>
public sealed class ApiBookService(
    ApiClient api,
    IBookService? fallback = null,
    TimeProvider? timeProvider = null) : IBookService
{
    public const int MaxPageSize = 100;
    private static readonly TimeSpan CategoryCacheTtl = TimeSpan.FromMinutes(5);

    private readonly ApiClient _api = api ?? throw new ArgumentNullException(nameof(api));
    private readonly IBookService _fallback = fallback ?? new MockBookService();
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

    public Task<ServiceResult<BookStockSummary>> GetStockSummaryAsync(CancellationToken cancellationToken = default)
        => _fallback.GetStockSummaryAsync(cancellationToken);

    public Task<ServiceResult<Book?>> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default)
        => _fallback.GetBookByCodeAsync(code, cancellationToken);

    public Task<ServiceResult<IReadOnlyList<Book>>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default)
        => _fallback.GetLowStockBooksAsync(maxAvailable, cancellationToken);

    public Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default)
        => _fallback.AddBookAsync(draft, cancellationToken);

    public Task<ServiceResult<Book>> UpdateBookAsync(string bookId, BookDraft draft, CancellationToken cancellationToken = default)
        => _fallback.UpdateBookAsync(bookId, draft, cancellationToken);

    public Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default)
        => _fallback.AddCopiesAsync(bookId, copies, cancellationToken);

    public Task<ServiceResult<IReadOnlyList<BookCopy>>> GetCopiesAsync(string bookId, CancellationToken cancellationToken = default)
        => _fallback.GetCopiesAsync(bookId, cancellationToken);

    public Task<ServiceResult<ScannedCopy?>> FindCopyAsync(string barcode, CancellationToken cancellationToken = default)
        => _fallback.FindCopyAsync(barcode, cancellationToken);

    public Task<ServiceResult<BookCopy>> SetCopyConditionAsync(string barcode, CopyCondition condition, string note, CancellationToken cancellationToken = default)
        => _fallback.SetCopyConditionAsync(barcode, condition, note, cancellationToken);

    public Task<ServiceResult<BookCopy>> UpdateCopyAsync(string barcode, string location, string note, CancellationToken cancellationToken = default)
        => _fallback.UpdateCopyAsync(barcode, location, note, cancellationToken);

    public Task<ServiceResult<IReadOnlyList<Book>>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default)
        => _fallback.GetFeaturedBooksAsync(count, cancellationToken);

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

    private static void AppendSlice(List<Book> target, IReadOnlyList<BookSummaryDto> source, int skip, int take)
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

    private static Book MapBook(BookSummaryDto dto) => new()
    {
        Id = ApiIds.ToUi(dto.BookId),
        Title = dto.Title,
        Isbn = dto.Isbn,
        Author = dto.AuthorName,
        Category = dto.CategoryName,
        Year = dto.PublishYear ?? 0,
        CallNumber = dto.CallNumber ?? string.Empty,
        CoverImagePath = string.IsNullOrWhiteSpace(dto.CoverImageUrl) ? null : dto.CoverImageUrl,
        TotalCopies = dto.TotalCopies,
        AvailableCopies = dto.AvailableCopies,
        StockStatus = MapStatus(dto.AvailabilityStatus),
        Rating = (double)dto.RatingAverage
    };

    private static Book MapBook(BookDetailDto dto)
    {
        var book = MapBook((BookSummaryDto)dto);
        book.Publisher = dto.Publisher ?? string.Empty;
        book.Price = dto.Price;
        book.Shelf = dto.ShelfLocation ?? string.Empty;
        book.Description = dto.Description ?? string.Empty;
        return book;
    }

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
