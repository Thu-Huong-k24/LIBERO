using System.Globalization;
using LIBERO.Models;
using LIBERO.Services.Data;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookSummaryDto = LIBERO.Contracts.Books.BookSummaryDto;
using CategoryDto = LIBERO.Contracts.Books.CategoryDto;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;
using UiPagedBooks = LIBERO.Models.PagedResult<LIBERO.Models.Book>;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="IBookService"/> gọi <c>LIBERO.Api</c>.
/// FE-201 (phần 1): triển khai tìm kiếm/lọc phân trang (<c>GET /api/books/search</c>) và thể loại (<c>GET /api/categories</c>);
/// các thao tác chi tiết sách (FE-201 phần 2 / BE-202) và quản lý kho/bản sao (FE-203 / BE-203..205) sẽ nối ở lát cắt tiếp theo.
/// </summary>
public sealed class ApiBookService(ApiClient api) : IBookService
{
    private readonly ApiClient _api = api ?? throw new ArgumentNullException(nameof(api));
    private volatile IReadOnlyDictionary<string, int>? _categoryIds;

    public async Task<ServiceResult<UiPagedBooks>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Max(1, query.PageSize);

        int? categoryId = null;
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var categoryKey = query.Category.Trim();
            var map = _categoryIds;
            if (map is null || !map.TryGetValue(categoryKey, out var resolvedId))
            {
                var fetched = await FetchCategoriesAsync(cancellationToken);
                if (fetched.Failure is not null)
                    return fetched.Failure.ToServiceResult<UiPagedBooks>();

                if (!fetched.Map.TryGetValue(categoryKey, out resolvedId))
                    return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(Array.Empty<Book>(), 0, page, pageSize));
            }

            categoryId = resolvedId;
        }

        var path = BuildSearchPath(query, categoryId, page, pageSize);
        var result = await _api.GetAsync<ContractPagedBooks>(path, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<UiPagedBooks>();

        var payload = result.Value!;
        var items = payload.Items.Select(MapBook).ToList();
        return ServiceResult<UiPagedBooks>.Ok(new UiPagedBooks(items, payload.TotalCount, payload.Page, payload.PageSize));
    }

    public async Task<ServiceResult<IReadOnlyList<string>>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var fetched = await FetchCategoriesAsync(cancellationToken);
        if (fetched.Failure is not null)
            return fetched.Failure.ToServiceResult<IReadOnlyList<string>>();

        return ServiceResult<IReadOnlyList<string>>.Ok(fetched.Names);
    }

    public Task<ServiceResult<Book?>> GetBookAsync(string id, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<Book?>("Xem chi tiết sách");

    public Task<ServiceResult<BookStockSummary>> GetStockSummaryAsync(CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<BookStockSummary>("Thống kê tồn kho");

    public Task<ServiceResult<Book?>> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<Book?>("Tra cứu sách theo mã");

    public Task<ServiceResult<IReadOnlyList<Book>>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<IReadOnlyList<Book>>("Sách sắp hết kho");

    public Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<Book>("Thêm sách mới");

    public Task<ServiceResult<Book>> UpdateBookAsync(string bookId, BookDraft draft, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<Book>("Cập nhật thông tin sách");

    public Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<Book>("Nhập thêm bản sao");

    public Task<ServiceResult<IReadOnlyList<BookCopy>>> GetCopiesAsync(string bookId, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<IReadOnlyList<BookCopy>>("Danh sách bản sao");

    public Task<ServiceResult<ScannedCopy?>> FindCopyAsync(string barcode, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<ScannedCopy?>("Tra cứu bản sao theo mã vạch");

    public Task<ServiceResult<BookCopy>> SetCopyConditionAsync(string barcode, CopyCondition condition, string note, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<BookCopy>("Cập nhật tình trạng bản sao");

    public Task<ServiceResult<BookCopy>> UpdateCopyAsync(string barcode, string location, string note, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<BookCopy>("Cập nhật thông tin bản sao");

    public Task<ServiceResult<IReadOnlyList<Book>>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default)
        => NotImplementedYetAsync<IReadOnlyList<Book>>("Sách nổi bật");

    private async Task<(IReadOnlyList<string> Names, IReadOnlyDictionary<string, int> Map, ApiFailure? Failure)> FetchCategoriesAsync(CancellationToken ct)
    {
        var result = await _api.GetAsync<CategoryDto[]>("api/categories", ct);
        if (!result.IsSuccess)
            return (Array.Empty<string>(), new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), result.Failure);

        var dtos = result.Value!;
        var map = new Dictionary<string, int>(dtos.Length, StringComparer.OrdinalIgnoreCase);
        var names = new List<string>(dtos.Length);
        foreach (var dto in dtos)
        {
            map.TryAdd(dto.CategoryName.Trim(), dto.CategoryId);
            names.Add(dto.CategoryName);
        }

        _categoryIds = map;
        return (names, map, null);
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

    private static Task<ServiceResult<T>> NotImplementedYetAsync<T>(string feature)
        => Task.FromResult(ServiceResult<T>.Fail($"Chức năng '{feature}' chưa nối API (đang chờ endpoint backend)."));
}
