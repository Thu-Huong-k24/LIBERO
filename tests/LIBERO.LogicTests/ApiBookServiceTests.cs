using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Controls;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Dashboard;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Time;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Dialogs;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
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
using InventoryStatsDto = LIBERO.Contracts.Books.InventoryStatsDto;
using UiRole = LIBERO.Models.UserRole;
using UpdateBookCopyRequest = LIBERO.Contracts.Books.UpdateBookCopyRequest;
using UpdateBookRequest = LIBERO.Contracts.Books.UpdateBookRequest;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-201 &amp; FE-203: kiểm thử adapter <see cref="ApiBookService"/> (tìm kiếm, thể loại, chi tiết, tra cứu ISBN/Barcode,
/// thêm/sửa sách, nhập thêm bản sao, thống kê kho) và luồng <see cref="AddEditBookViewModel"/>/<see cref="ManageBooksViewModel"/> trong LogicHarness.
/// </summary>
public static class ApiBookServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        CategoriesMappingAndCache();
        SearchQueryAndDtoMapping();
        BookDetailMappingAndErrors();
        LookupEndpointsMappingAndErrors();
        CreateUpdateAndAddCopiesMappingAndErrors();
        InventoryStatsMappingAndErrors();
        LargePageExportPagination();
        OutOfRangePageClamping();
        BookModelBackwardCompatibilityAndGuards();
        ErrorMappingAndFailures();
        CancellationAndFallbackDelegation();
        DashboardBooksMappingErrorsAndViewModels();
        CatalogFlagSelection();
        ViewModelsWithApiBookService();
        AddEditBookViewModelWithApiBookService();
        AddEditBookViewModelRejectsBadIsbnAndPrice();
        UploadCoverMappingAndErrors();
        AddEditBookCoverFlowWithApiBookService();
        CopyEndpointsAndDialogWithApiBookService();
    }

    // ---------- Hỗ trợ ----------

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string?> RequestBodies { get; } = [];
        public List<string?> RequestMediaTypes { get; } = [];
        public List<IReadOnlyList<(string? Name, string? FileName, string? MediaType, byte[] Bytes)>> RequestMultipartParts { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            RequestMediaTypes.Add(request.Content?.Headers.ContentType?.MediaType);
            if (request.Content is MultipartFormDataContent multipart)
            {
                var parts = new List<(string?, string?, string?, byte[])>();
                foreach (var part in multipart)
                {
                    var disp = part.Headers.ContentDisposition;
                    var bytes = await part.ReadAsByteArrayAsync(CancellationToken.None);
                    parts.Add((disp?.Name?.Trim('"'), disp?.FileName?.Trim('"'), part.Headers.ContentType?.MediaType, bytes));
                }
                RequestMultipartParts.Add(parts);
                RequestBodies.Add(null);
            }
            else
            {
                RequestMultipartParts.Add([]);
                RequestBodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(CancellationToken.None));
            }
            return await respond(request);
        }
    }

    private sealed class FakeToasts : IToastService
    {
        public List<(ToastKind Kind, string? Title, string Message)> Shown { get; } = [];
        public ToastViewModel? CurrentToast => null;
        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null) => Shown.Add((kind, title, message));
        public void Dismiss() { }
    }

    private sealed class FakeTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtc;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json")
    };

    private static (ApiBookService Service, DemoSessionContext Session, InMemoryTokenStore Tokens, FakeToasts Toasts, StubHandler Stub)
        NewService(
            Func<HttpRequestMessage, Task<HttpResponseMessage>> respond,
            bool signedIn = true,
            IBookService? fallback = null,
            TimeProvider? timeProvider = null)
    {
        var stub = new StubHandler(respond);
        var tokens = new InMemoryTokenStore();
        tokens.Set("jwt-reader");
        var session = new DemoSessionContext();
        if (signedIn)
            session.SignIn(new AuthenticatedUser("1", "Nguyễn Văn A", "a@libero.local", UiRole.Reader));
        SessionTokenBinding.Attach(session, tokens);

        var toasts = new FakeToasts();
        var uiHandler = new UiApiFailureHandler(session, toasts, tokens);
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, tokens, uiHandler, stub);
        return (new ApiBookService(client, fallback, timeProvider), session, tokens, toasts, stub);
    }

    private static CategoryDto[] SampleCategories() =>
    [
        new CategoryDto { CategoryId = 3, CategoryName = "Công nghệ thông tin", Description = "Lập trình" },
        new CategoryDto { CategoryId = 7, CategoryName = "Kinh tế", Description = "Tài chính" }
    ];

    private static BookSummaryDto SampleBookDto(
        int id = 42,
        string title = "Giải thuật và Lập trình",
        string isbn = "978-604-0-00101-1",
        string author = "Đỗ Xuân Lôi",
        string category = "Công nghệ thông tin",
        int? year = 2022,
        string? callNumber = "005.1 DO",
        string? coverUrl = "https://cdn.example.com/covers/42.png",
        int totalCopies = 6,
        int availableCopies = 4,
        BookAvailabilityStatus status = BookAvailabilityStatus.Available,
        decimal rating = 4.5m) => new()
    {
        BookId = id,
        Title = title,
        Isbn = isbn,
        AuthorName = author,
        CategoryName = category,
        PublishYear = year,
        CallNumber = callNumber,
        CoverImageUrl = coverUrl,
        TotalCopies = totalCopies,
        AvailableCopies = availableCopies,
        AvailabilityStatus = status,
        RatingAverage = rating
    };

    private static BookDetailDto SampleBookDetailDto(
        int id = 42,
        string title = "Giải thuật và Lập trình",
        string isbn = "978-604-0-00101-1",
        string author = "Đỗ Xuân Lôi",
        string category = "Công nghệ thông tin",
        int? year = 2022,
        string? callNumber = "005.1 DO",
        string? coverUrl = "https://cdn.example.com/covers/42.png",
        int totalCopies = 6,
        int availableCopies = 4,
        BookAvailabilityStatus status = BookAvailabilityStatus.Available,
        decimal rating = 4.5m,
        string? publisher = "NXB Khoa học Kỹ thuật",
        decimal price = 145_000m,
        string? shelfLocation = "Tầng 3 · A2",
        string? description = "Giáo trình giải thuật.",
        bool isActive = true) => new()
    {
        BookId = id,
        Title = title,
        Isbn = isbn,
        AuthorId = 11,
        AuthorName = author,
        CategoryId = 3,
        CategoryName = category,
        PublishYear = year,
        CallNumber = callNumber,
        CoverImageUrl = coverUrl,
        TotalCopies = totalCopies,
        AvailableCopies = availableCopies,
        AvailabilityStatus = status,
        RatingAverage = rating,
        Publisher = publisher,
        Price = price,
        ShelfLocation = shelfLocation,
        Description = description,
        IsActive = isActive,
        IsWishlisted = null,
        CanReview = null
    };

    private static Dictionary<string, string> ParseQuery(Uri uri)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var raw = uri.Query.TrimStart('?');
        if (raw.Length == 0) return dict;
        foreach (var part in raw.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            dict[Uri.UnescapeDataString(kv[0])] = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : string.Empty;
        }
        return dict;
    }

    // ---------- Thể loại & cache TTL ----------

    private static void CategoriesMappingAndCache()
    {
        Group("FE-201 · ApiBookService.GetCategoriesAsync, khử trùng và TTL cache");

        var (svc, _, _, _, stub) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories())));
        var result = Await(svc.GetCategoriesAsync());

        Check(result.Success, "tải danh sách thể loại thành công");
        Eq(2, result.Value!.Count, "đủ 2 thể loại");
        Eq("Công nghệ thông tin", result.Value[0], "giữ thứ tự và tiếng Việt có dấu");
        Eq("Kinh tế", result.Value[1], "thể loại thứ hai");
        Eq(HttpMethod.Get, stub.Requests[0].Method, "dùng GET");
        Eq("http://localhost:5080/api/categories", stub.Requests[0].RequestUri?.ToString(), "đúng route api/categories");
        Eq("jwt-reader", stub.Requests[0].Headers.Authorization?.Parameter, "gắn Bearer token");

        // Khử trùng danh mục chỉ khác hoa/thường hoặc khoảng trắng + cache hết hạn theo TTL
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero));
        var categoryCalls = 0;
        var (svcCache, _, _, _, stubCache) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/categories")
            {
                categoryCalls++;
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new[]
                {
                    new CategoryDto { CategoryId = 7, CategoryName = "Kinh tế" },
                    new CategoryDto { CategoryId = 99, CategoryName = "kinh tế " },
                    new CategoryDto { CategoryId = 8, CategoryName = "Lịch sử" }
                }));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = [],
                Page = 1,
                PageSize = 8,
                TotalCount = 0
            }));
        }, timeProvider: clock);

        var deduped = Await(svcCache.GetCategoriesAsync());
        Eq(2, deduped.Value!.Count, "khử trùng danh mục khác hoa/thường hoặc khoảng trắng");
        Eq("Kinh tế", deduped.Value[0], "giữ mục đầu tiên");

        Await(svcCache.GetBooksAsync(new BookQuery(Category: "Kinh tế")));
        Eq(1, categoryCalls, "trong TTL 5 phút không gọi lại /api/categories");

        clock.Advance(TimeSpan.FromMinutes(5));
        Await(svcCache.GetBooksAsync(new BookQuery(Category: "Kinh tế")));
        Eq(2, categoryCalls, "sau khi hết TTL 5 phút tự làm mới /api/categories");
        Eq("7", ParseQuery(stubCache.Requests[^1].RequestUri!)["categoryId"], "ánh xạ đúng categoryId=7");
    }

    // ---------- Tìm kiếm & ánh xạ DTO ----------

    private static void SearchQueryAndDtoMapping()
    {
        Group("FE-201 · ApiBookService.GetBooksAsync & ánh xạ BookSummaryDto → Book");

        var dto1 = SampleBookDto();
        var dto2 = SampleBookDto(
            id: 99,
            title: "Sách không năm không ảnh",
            isbn: "9780132350884",
            author: "Robert C. Martin",
            category: "Kinh tế",
            year: null,
            callNumber: null,
            coverUrl: "   ",
            totalCopies: 5,
            availableCopies: 2,
            status: BookAvailabilityStatus.Available, // cố ý khác AvailableCopies=2 để kiểm client không tự suy ra
            rating: 0m);
        var dto3 = SampleBookDto(id: 100, totalCopies: 2, availableCopies: 0, status: BookAvailabilityStatus.Unavailable);
        var dto4 = SampleBookDto(id: 101, totalCopies: 3, availableCopies: 1, status: BookAvailabilityStatus.Limited);

        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

            var page = new ContractPagedBooks
            {
                Items = [dto1, dto2, dto3, dto4],
                Page = 2,
                PageSize = 4,
                TotalCount = 15
            };
            return Task.FromResult(JsonResponse(HttpStatusCode.OK, page));
        });

        Check(Await(svc.GetCategoriesAsync()).Success, "nạp trước thể loại");
        var res = Await(svc.GetBooksAsync(new BookQuery(" giải thuật ", "Công nghệ thông tin", StockStatus.Limited, Page: 2, PageSize: 4)));

        Check(res.Success, "tìm kiếm thành công");
        Eq(2, stub.Requests.Count, "không gọi lại api/categories khi đã có trong cache");
        var searchUri = stub.Requests[1].RequestUri!.AbsoluteUri;
        Check(searchUri.StartsWith("http://localhost:5080/api/books/search?"), "đúng endpoint api/books/search");
        Check(searchUri.Contains("query=gi%E1%BA%A3i%20thu%E1%BA%ADt"), "query được trim và URL-encode", searchUri);
        Check(searchUri.Contains("categoryId=3"), "đổi tên thể loại sang categoryId=3", searchUri);
        Check(searchUri.Contains("status=Limited"), "trạng thái Limited", searchUri);
        Check(searchUri.Contains("page=2") && searchUri.Contains("pageSize=4"), "truyền đúng page và pageSize", searchUri);

        var paged = res.Value!;
        Eq(15, paged.TotalCount, "giữ TotalCount");
        Eq(2, paged.Page, "giữ Page");
        Eq(4, paged.PageSize, "giữ PageSize");
        Eq(4, paged.Items.Count, "đủ 4 sách");

        var b1 = paged.Items[0];
        Eq("42", b1.Id, "đổi BookId 42 → '42'");
        Eq("Giải thuật và Lập trình", b1.Title, "Title");
        Eq("978-604-0-00101-1", b1.Isbn, "Isbn");
        Eq("Đỗ Xuân Lôi", b1.Author, "AuthorName → Author");
        Eq("Công nghệ thông tin", b1.Category, "CategoryName → Category");
        Eq(2022, b1.Year, "PublishYear → Year");
        Eq("005.1 DO", b1.CallNumber, "CallNumber");
        Eq("https://cdn.example.com/covers/42.png", b1.CoverImagePath, "CoverImageUrl → CoverImagePath");
        Eq(6, b1.TotalCopies, "TotalCopies vẫn giữ được dù Copies rỗng");
        Eq(4, b1.AvailableCopies, "AvailableCopies vẫn giữ được dù Copies rỗng");
        Eq(StockStatus.Available, b1.StockStatus, "AvailabilityStatus.Available → StockStatus.Available");
        Eq(4.5, b1.Rating, "RatingAverage → Rating");
        Eq(0, b1.Copies.Count, "không tự sinh BookCopy giả");

        var b2 = paged.Items[1];
        Eq("99", b2.Id, "BookId 99 → '99'");
        Eq(0, b2.Year, "PublishYear null → 0");
        Eq(string.Empty, b2.CallNumber, "CallNumber null → chuỗi rỗng");
        Check(b2.CoverImagePath is null, "CoverImageUrl rỗng/khoảng trắng → null");
        Eq(StockStatus.Available, b2.StockStatus, "tin cậy AvailabilityStatus từ server (không tự suy ra từ AvailableCopies=2)");

        Eq(StockStatus.Unavailable, paged.Items[2].StockStatus, "AvailabilityStatus.Unavailable → StockStatus.Unavailable");
        Eq(StockStatus.Limited, paged.Items[3].StockStatus, "AvailabilityStatus.Limited → StockStatus.Limited");

        // Chưa gọi GetCategoriesAsync mà lọc thẳng theo Category → tự tải api/categories một lần rồi search
        var (svcLazy, _, _, _, stubLazy) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = [],
                Page = 1,
                PageSize = 8,
                TotalCount = 0
            }));
        });
        var lazyRes = Await(svcLazy.GetBooksAsync(new BookQuery(Category: "kinh tế")));
        Check(lazyRes.Success && stubLazy.Requests.Count == 2, "lọc theo tên thể loại khi chưa có cache → tự gọi api/categories trước rồi search");
        Check(stubLazy.Requests[0].RequestUri!.AbsolutePath == "/api/categories", "request đầu là /api/categories");
        Check(stubLazy.Requests[1].RequestUri!.Query.Contains("categoryId=7"), "so khớp không phân biệt hoa thường → categoryId=7");

        // Thể loại không tồn tại trên server → trả trang rỗng (Page=1) mà không gọi /api/books/search với id bậy
        var unknownCatRes = Await(svcLazy.GetBooksAsync(new BookQuery(Category: "Không tồn tại", Page: 2, PageSize: 8)));
        Check(unknownCatRes.Success && unknownCatRes.Value!.Items.Count == 0 && unknownCatRes.Value.TotalCount == 0 && unknownCatRes.Value.Page == 1,
            "thể loại không tồn tại trả trang rỗng Page=1");
        Eq(3, stubLazy.Requests.Count, "thử làm mới categories một lần và không gọi /api/books/search với id bậy");

        // Truy vấn mặc định không gửi tham số rỗng và kẹp page/pageSize tối thiểu 1
        var (svcDefault, _, _, _, stubDefault) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
        {
            Items = [],
            Page = 1,
            PageSize = 1,
            TotalCount = 0
        })));
        Await(svcDefault.GetBooksAsync(new BookQuery(Page: 0, PageSize: 0)));
        Eq("http://localhost:5080/api/books/search?page=1&pageSize=1", stubDefault.Requests[0].RequestUri!.ToString(),
            "truy vấn rỗng không gửi query/categoryId/status và kẹp page/pageSize >= 1");
    }

    // ---------- Chi tiết sách (FE-201 phần 2) ----------

    private static void BookDetailMappingAndErrors()
    {
        Group("FE-201 · ApiBookService.GetBookAsync & ánh xạ BookDetailDto → Book");

        // 1) Happy path ánh xạ đầy đủ trường BookDetailDto
        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/books/42")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto()));
            if (req.RequestUri.AbsolutePath == "/api/books/99")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                    id: 99,
                    year: null,
                    callNumber: null,
                    coverUrl: " ",
                    totalCopies: 3,
                    availableCopies: 2,
                    status: BookAvailabilityStatus.Available, // kiểm client tin cậy AvailabilityStatus
                    publisher: null,
                    price: 0m,
                    shelfLocation: null,
                    description: null)));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy đầu sách." }));
        });

        var res42 = Await(svc.GetBookAsync("42"));
        Check(res42.Success && res42.Value is not null, "tải chi tiết sách 42 thành công");
        Eq(HttpMethod.Get, stub.Requests[0].Method, "dùng GET");
        Eq("http://localhost:5080/api/books/42", stub.Requests[0].RequestUri?.ToString(), "đúng route api/books/{id}");
        Eq("jwt-reader", stub.Requests[0].Headers.Authorization?.Parameter, "gắn Bearer token");

        var b42 = res42.Value!;
        Eq("42", b42.Id, "BookId 42 → '42'");
        Eq("Giải thuật và Lập trình", b42.Title, "Title");
        Eq("978-604-0-00101-1", b42.Isbn, "Isbn");
        Eq("Đỗ Xuân Lôi", b42.Author, "AuthorName → Author");
        Eq("Công nghệ thông tin", b42.Category, "CategoryName → Category");
        Eq(2022, b42.Year, "PublishYear → Year");
        Eq("005.1 DO", b42.CallNumber, "CallNumber");
        Eq("https://cdn.example.com/covers/42.png", b42.CoverImagePath, "CoverImageUrl → CoverImagePath");
        Eq(6, b42.TotalCopies, "TotalCopies");
        Eq(4, b42.AvailableCopies, "AvailableCopies");
        Eq(StockStatus.Available, b42.StockStatus, "StockStatus");
        Eq(4.5, b42.Rating, "Rating");
        Eq("NXB Khoa học Kỹ thuật", b42.Publisher, "Publisher");
        Eq(145_000m, b42.Price, "Price");
        Eq("Tầng 3 · A2", b42.Shelf, "ShelfLocation → Shelf");
        Eq("Giáo trình giải thuật.", b42.Description, "Description");
        Eq(0, b42.Copies.Count, "không tự sinh BookCopy giả");

        // 2) Trường nullable trên BookDetailDto
        var res99 = Await(svc.GetBookAsync("99"));
        Check(res99.Success && res99.Value is not null, "tải chi tiết sách 99 có trường nullable");
        var b99 = res99.Value!;
        Eq(0, b99.Year, "PublishYear null → 0");
        Eq(string.Empty, b99.CallNumber, "CallNumber null → rỗng");
        Check(b99.CoverImagePath is null, "CoverImageUrl trắng → null");
        Eq(string.Empty, b99.Publisher, "Publisher null → rỗng");
        Eq(string.Empty, b99.Shelf, "ShelfLocation null → rỗng");
        Eq(string.Empty, b99.Description, "Description null → rỗng");
        Eq(StockStatus.Available, b99.StockStatus, "tin cậy AvailabilityStatus từ server");

        // 3) 404 NotFound → thành công với Value = null (D-33)
        var resNotFound = Await(svc.GetBookAsync("9999"));
        Check(resNotFound.Success && resNotFound.Value is null, "404 → Success=true và Value=null (D-33)");

        // 4) Id không hợp lệ → Fail, không gửi HTTP request
        stub.Requests.Clear();
        foreach (var bad in new[] { "", " ", "abc", "-1", "0", "B001" })
        {
            var invalid = Await(svc.GetBookAsync(bad));
            Check(!invalid.Success && !string.IsNullOrWhiteSpace(invalid.Message), $"id '{bad}' → Fail rõ ràng");
        }
        Eq(0, stub.Requests.Count, "id không hợp lệ không gửi request lên API");

        // 5) Lỗi 401, 403 ACCOUNT_LOCKED, 403, 500, mất mạng cho GetBookAsync
        var (s401, sess401, tok401, _, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "Phiên hết hạn." })));
        var r401 = Await(s401.GetBookAsync("42"));
        Check(!r401.Success && !sess401.IsSignedIn && tok401.Token is null, "GetBookAsync 401 → Fail và đăng xuất");

        var (sLocked, sessLocked, tokLocked, _, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Khóa.", Code = ApiErrorCodes.AccountLocked })));
        var rLocked = Await(sLocked.GetBookAsync("42"));
        Check(!rLocked.Success && rLocked.ErrorCode == ApiErrorCodes.AccountLocked && !sessLocked.IsSignedIn && tokLocked.Token is null,
            "GetBookAsync 403 ACCOUNT_LOCKED → Fail kèm Code và đăng xuất");

        var (s403, sess403, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Không có quyền." })));
        var r403 = Await(s403.GetBookAsync("42"));
        Check(!r403.Success && sess403.IsSignedIn, "GetBookAsync 403 → Fail và giữ phiên");

        var (s500, _, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.InternalServerError, new ApiError { Status = 500, Message = "DB crash" })));
        var r500 = Await(s500.GetBookAsync("42"));
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "GetBookAsync 500 → Fail thông báo chung");

        var (sNet, _, _, _, _) = NewService(_ => throw new HttpRequestException("offline"));
        var rNet = Await(sNet.GetBookAsync("42"));
        Check(!rNet.Success && rNet.Message == ApiFailure.NetworkMessage, "GetBookAsync mất mạng → Fail NetworkMessage");
    }

    // ---------- Xuất CSV / PageSize > 100 ----------

    private static void LargePageExportPagination()
    {
        Group("FE-201 · PageSize > 100 (xuất CSV) tự chia trang MaxPageSize=100");

        var allDtos = Enumerable.Range(1, 250)
            .Select(i => SampleBookDto(id: i, title: $"Sách {i:D3}"))
            .ToList();

        var (svc, _, _, _, stub) = NewService(req =>
        {
            var q = ParseQuery(req.RequestUri!);
            var page = int.Parse(q["page"]);
            var pageSize = int.Parse(q["pageSize"]);
            if (pageSize > ApiBookService.MaxPageSize)
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.BadRequest, new ApiError
                {
                    Status = 400,
                    Message = "Số dòng mỗi trang không được vượt quá 100.",
                    Code = ApiErrorCodes.ValidationFailed
                }));
            }

            var slice = allDtos.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = slice,
                Page = page,
                PageSize = pageSize,
                TotalCount = allDtos.Count
            }));
        });

        var exportRes = Await(svc.GetBooksAsync(new BookQuery(Page: 1, PageSize: int.MaxValue)));
        Check(exportRes.Success, "lấy toàn bộ sách với PageSize=int.MaxValue không bị 400");
        Eq(250, exportRes.Value!.Items.Count, "gom đủ 250 đầu sách qua 3 trang");
        Eq(250, exportRes.Value.TotalCount, "TotalCount=250");
        Eq(3, stub.Requests.Count, "gọi đúng 3 request (100 + 100 + 50)");
        Check(stub.Requests.All(r => ParseQuery(r.RequestUri!)["pageSize"] == "100"), "mọi request đều dùng pageSize=100");
        Eq("1", exportRes.Value.Items[0].Id, "giữ đúng thứ tự từ đầu sách 1");
        Eq("250", exportRes.Value.Items[^1].Id, "đến đầu sách 250");
    }

    // ---------- Trang ngoài phạm vi ----------

    private static void OutOfRangePageClamping()
    {
        Group("FE-201 · Kẹp trang ngoài phạm vi giống MockBookService");

        var allDtos = Enumerable.Range(1, 6)
            .Select(i => SampleBookDto(id: i, title: $"Sách {i}"))
            .ToList();

        var (svc, _, _, _, stub) = NewService(req =>
        {
            var q = ParseQuery(req.RequestUri!);
            var page = int.Parse(q["page"]);
            var pageSize = int.Parse(q["pageSize"]);
            var slice = allDtos.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = slice,
                Page = page,
                PageSize = pageSize,
                TotalCount = allDtos.Count
            }));
        });

        // Yêu cầu trang 3 khi chỉ có 2 trang (6 sách, 4/trang) → kẹp về trang 2 và tải lại dữ liệu trang 2
        var res = Await(svc.GetBooksAsync(new BookQuery(Page: 3, PageSize: 4)));
        Check(res.Success, "kẹp trang ngoài phạm vi thành công");
        Eq(2, res.Value!.Page, "trả về Page=2 (trang cuối hợp lệ)");
        Eq(2, res.Value.Items.Count, "có đủ 2 sách của trang 2");
        Eq("5", res.Value.Items[0].Id, "đúng sách đầu trang 2");
        Eq(2, stub.Requests.Count, "gọi trang 3 thấy rỗng + TotalCount=6 → gọi lại trang 2");

        // TotalCount = 0 với Page = 3 → trả Page = 1
        var (svcEmpty, _, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
        {
            Items = [],
            Page = 3,
            PageSize = 4,
            TotalCount = 0
        })));
        var emptyRes = Await(svcEmpty.GetBooksAsync(new BookQuery(Page: 3, PageSize: 4)));
        Check(emptyRes.Success && emptyRes.Value!.Page == 1 && emptyRes.Value.Items.Count == 0,
            "TotalCount=0 vẫn chuẩn hóa Page=1");
    }

    // ---------- Model Book ----------

    private static void BookModelBackwardCompatibilityAndGuards()
    {
        Group("FE-201 · Model Book tương thích ngược & chặn gán đè khi đã có Copies");

        var mockBook = new Book
        {
            Id = "B1",
            Title = "Mock",
            Author = "A",
            Isbn = "123",
            Category = "CNTT"
        };
        mockBook.Copies.Add(new BookCopy { Barcode = "LB-1", BookId = "B1", Status = CopyStatus.Available });
        mockBook.Copies.Add(new BookCopy { Barcode = "LB-2", BookId = "B1", Status = CopyStatus.Borrowed });
        Eq(2, mockBook.TotalCopies, "có Copies thì TotalCopies đếm từ Copies");
        Eq(1, mockBook.AvailableCopies, "có Copies thì AvailableCopies đếm bản Available");
        Eq(StockStatus.Limited, mockBook.StockStatus, "có Copies thì StockStatus tính theo BR-08");

        Check(Throws<InvalidOperationException>(() => mockBook.TotalCopies = 10),
            "gán TotalCopies khi đã có Copies ném InvalidOperationException");
        Check(Throws<InvalidOperationException>(() => mockBook.AvailableCopies = 10),
            "gán AvailableCopies khi đã có Copies ném InvalidOperationException");
        Check(Throws<InvalidOperationException>(() => mockBook.StockStatus = StockStatus.Available),
            "gán StockStatus khi đã có Copies ném InvalidOperationException");

        var apiBook = new Book { Id = "42", Title = "API", Author = "B", Isbn = "456", Category = "Kinh tế" };
        Check(Throws<ArgumentOutOfRangeException>(() => apiBook.TotalCopies = -1), "TotalCopies âm bị từ chối");
        Check(Throws<ArgumentOutOfRangeException>(() => apiBook.AvailableCopies = -1), "AvailableCopies âm bị từ chối");
    }

    private static bool Throws<TEx>(Action action) where TEx : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (TEx)
        {
            return true;
        }
    }

    // ---------- Ánh xạ lỗi ----------

    private static void ErrorMappingAndFailures()
    {
        Group("FE-201 · ApiBookService xử lý lỗi (401, 403, 400, 409, 500, mất mạng)");

        // 401 → Fail + đăng xuất + xóa token
        var (s401, sess401, tok401, toast401, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Unauthorized,
            new ApiError { Status = 401, Message = "Phiên đăng nhập đã hết hạn." })));
        var r401 = Await(s401.GetBooksAsync(new BookQuery()));
        Check(!r401.Success && r401.Message == "Phiên đăng nhập đã hết hạn.", "401 → Fail mang thông báo server");
        Check(!sess401.IsSignedIn && tok401.Token is null && toast401.Shown.Count == 1, "401 đăng xuất, xóa token và toast");

        // 403 ACCOUNT_LOCKED → Fail + ErrorCode + đăng xuất
        var (sLocked, sessLocked, tokLocked, toastLocked, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Forbidden,
            new ApiError { Status = 403, Message = "Tài khoản đã bị khóa.", Code = ApiErrorCodes.AccountLocked })));
        var rLocked = Await(sLocked.GetCategoriesAsync());
        Check(!rLocked.Success && rLocked.ErrorCode == ApiErrorCodes.AccountLocked && rLocked.Message == "Tài khoản đã bị khóa.",
            "403 ACCOUNT_LOCKED → Fail kèm Code và Message");
        Check(!sessLocked.IsSignedIn && tokLocked.Token is null && toastLocked.Shown.Any(t => t.Kind == ToastKind.Danger),
            "403 ACCOUNT_LOCKED đăng xuất và toast Danger");

        // 403 khác → Fail nhưng giữ phiên
        var (s403, sess403, _, toast403, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Forbidden,
            new ApiError { Status = 403, Message = "Bạn không có quyền truy cập." })));
        var r403 = Await(s403.GetBooksAsync(new BookQuery()));
        Check(!r403.Success && sess403.IsSignedIn && toast403.Shown.Any(t => t.Kind == ToastKind.Danger),
            "403 Forbidden → Fail, toast Danger, giữ phiên");

        // 400 Validation kèm FieldErrors
        var fields = new Dictionary<string, string[]> { ["Status"] = ["Trạng thái sách không hợp lệ."] };
        var (s400, _, _, toast400, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.BadRequest,
            new ApiError { Status = 400, Message = "Dữ liệu không hợp lệ.", Code = ApiErrorCodes.ValidationFailed, FieldErrors = fields })));
        var r400 = Await(s400.GetBooksAsync(new BookQuery(PageSize: 50)));
        Check(!r400.Success && r400.ErrorCode == ApiErrorCodes.ValidationFailed
            && r400.FieldErrors?["Status"][0] == "Trạng thái sách không hợp lệ.",
            "400 → Fail giữ nguyên Code và FieldErrors");
        Eq(0, toast400.Shown.Count, "400 có FieldErrors không bắn toast chung");

        // 409 Conflict kèm Code
        var (s409, sess409, _, toast409, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Conflict,
            new ApiError { Status = 409, Message = "Xung đột dữ liệu.", Code = ApiErrorCodes.BookUnavailable })));
        var r409 = Await(s409.GetBooksAsync(new BookQuery()));
        Check(!r409.Success && r409.ErrorCode == ApiErrorCodes.BookUnavailable && sess409.IsSignedIn,
            "409 → Fail giữ Code và giữ phiên");
        Check(toast409.Shown.Any(t => t.Kind == ToastKind.Warning), "409 toast Warning theo Code");

        // 500 Server → Fail thông báo chung (không lộ chi tiết nội bộ)
        var (s500, _, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.InternalServerError,
            new ApiError { Status = 500, Message = "Secret stack trace" })));
        var r500 = Await(s500.GetBooksAsync(new BookQuery()));
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage && !r500.Message.Contains("Secret"),
            "500 → Fail dùng thông báo chung, không lộ chi tiết");

        // Mất mạng → Fail NetworkMessage
        var (sNet, _, _, _, _) = NewService(_ => throw new HttpRequestException("connection refused"));
        var rNet = Await(sNet.GetCategoriesAsync());
        Check(!rNet.Success && rNet.Message == ApiFailure.NetworkMessage, "mất mạng → Fail với NetworkMessage");

        // Lỗi khi tự nạp thể loại ở GetBooksAsync(Category: ...) cũng trả Fail cho UI
        var (sCatFail, _, _, _, _) = NewService(_ => throw new HttpRequestException("down"));
        var rCatFail = Await(sCatFail.GetBooksAsync(new BookQuery(Category: "Kinh tế")));
        Check(!rCatFail.Success && rCatFail.Message == ApiFailure.NetworkMessage,
            "lỗi tải thể loại trong GetBooksAsync(Category) → Fail đúng thông báo");
    }

    private static void CancellationAndFallbackDelegation()
    {
        Group("FE-201 · Hủy chủ động & ủy quyền fallback cho hàm chưa có endpoint (BE-203..205)");
        MockDataSeed.Reset();

        var (svc, _, _, toasts, stub) = NewService(_ => throw new TaskCanceledException());
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var cancelledSearch = false;
        try
        {
            Await(svc.GetBooksAsync(new BookQuery(), cts.Token));
        }
        catch (OperationCanceledException)
        {
            cancelledSearch = true;
        }

        var cancelledDetail = false;
        try
        {
            Await(svc.GetBookAsync("42", cts.Token));
        }
        catch (OperationCanceledException)
        {
            cancelledDetail = true;
        }

        var cancelledCopies = false;
        try
        {
            Await(svc.GetCopiesAsync("42", cts.Token));
        }
        catch (OperationCanceledException)
        {
            cancelledCopies = true;
        }

        Check(cancelledSearch && cancelledDetail && cancelledCopies,
            "hủy chủ động GetBooksAsync, GetBookAsync và GetCopiesAsync đều ném OperationCanceledException");
        Eq(0, toasts.Shown.Count, "hủy chủ động không bắn toast lỗi");
    }

    private static void DashboardBooksMappingErrorsAndViewModels()
    {
        Group("BE-307 · GetLowStockBooksAsync & GetFeaturedBooksAsync gọi GET /api/dashboard");

        var low1 = SampleBookDto(id: 21, title: "Sách Hết Hàng", availableCopies: 0, totalCopies: 3);
        var low2 = SampleBookDto(id: 22, title: "Sách Còn Ít", availableCopies: 3, totalCopies: 5);
        var lowAbove = SampleBookDto(id: 23, title: "Sách Vượt Ngưỡng", availableCopies: 4, totalCopies: 5);
        var libDashboard = new DashboardDto
        {
            Role = ContractRole.Librarian,
            Librarian = new LibrarianDashboardDto
            {
                BorrowsToday = 2,
                ReturnsToday = 1,
                PendingReservationCount = 0,
                OverdueLoanCount = 0,
                PendingReservations = [],
                LowStockBooks = [low1, low2, lowAbove]
            }
        };

        var (libSvc, _, _, _, libStub) = NewService(req =>
            Task.FromResult(req.RequestUri!.PathAndQuery == "/api/dashboard"
                ? JsonResponse(HttpStatusCode.OK, libDashboard)
                : JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "404" })));

        var lowRes = Await(libSvc.GetLowStockBooksAsync(3));
        Check(lowRes.Success && lowRes.Value is not null, "GetLowStockBooksAsync → thành công");
        Eq(2, lowRes.Value!.Count, "lọc đúng AvailableCopies <= maxAvailable (3)");
        Check(lowRes.Value[0].Id == "21" && lowRes.Value[1].Id == "22", "giữ thứ tự từ API và đổi id int → string");
        Eq("/api/dashboard", libStub.Requests.Single().RequestUri!.PathAndQuery, "gọi GET /api/dashboard");

        var new1 = SampleBookDto(id: 31, title: "Sách Mới 1", availableCopies: 5, totalCopies: 5);
        var new2 = SampleBookDto(id: 32, title: "Sách Mới 2", availableCopies: 2, totalCopies: 2);
        var new3 = SampleBookDto(id: 33, title: "Sách Mới 3", availableCopies: 4, totalCopies: 4);
        var readerDashboard = new DashboardDto
        {
            Role = ContractRole.Reader,
            Reader = new ReaderDashboardDto
            {
                ActiveLoanCount = 1,
                MaxLoans = 5,
                ActiveReservationCount = 0,
                UnpaidFineAmount = 0m,
                DueSoonLoans = [],
                NewArrivals = [new1, new2, new3]
            }
        };

        var (readerSvc, _, _, _, readerStub) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, readerDashboard)));
        var zeroFeatured = Await(readerSvc.GetFeaturedBooksAsync(0));
        Check(zeroFeatured.Success && zeroFeatured.Value!.Count == 0 && readerStub.Requests.Count == 0,
            "GetFeaturedBooksAsync(0) → danh sách rỗng, không gọi HTTP");

        var featured = Await(readerSvc.GetFeaturedBooksAsync(2));
        Check(featured.Success && featured.Value!.Count == 2, "GetFeaturedBooksAsync(2) → cắt đúng 2 cuốn");
        Check(featured.Value![0].Id == "31" && featured.Value[1].Title == "Sách Mới 2", "ánh xạ NewArrivals → Book");
        Eq(1, readerStub.Requests.Count, "chỉ gọi GET /api/dashboard một lần");

        // Sai vai trò / thiếu nhánh
        Eq(ApiBookService.InvalidDashboardResponseMessage, Await(readerSvc.GetLowStockBooksAsync(3)).Message,
            "GetLowStockBooksAsync khi vai trò là Reader → InvalidDashboardResponseMessage");
        Eq(ApiBookService.InvalidDashboardResponseMessage, Await(libSvc.GetFeaturedBooksAsync(5)).Message,
            "GetFeaturedBooksAsync khi vai trò là Librarian → InvalidDashboardResponseMessage");

        // Lỗi 401, 403, 500, mất mạng
        var (s401, sess401, tok401, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "401" })));
        Check(!Await(s401.GetLowStockBooksAsync(3)).Success && !sess401.IsSignedIn && tok401.Token is null, "GetLowStockBooksAsync 401 → Fail + đăng xuất");

        var (s403, sess403, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.Forbidden, new ApiError { Status = 403, Code = ApiErrorCodes.AccountLocked, Message = "Khóa" })));
        var r403 = Await(s403.GetFeaturedBooksAsync(5));
        Check(!r403.Success && r403.ErrorCode == ApiErrorCodes.AccountLocked && !sess403.IsSignedIn, "GetFeaturedBooksAsync 403 ACCOUNT_LOCKED → Fail + đăng xuất");

        var (s500, _, _, _, _) = NewService(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        Eq(ApiFailure.ServerMessage, Await(s500.GetLowStockBooksAsync(3)).Message, "GetLowStockBooksAsync 500 → ServerMessage");
        Eq(ApiFailure.ServerMessage, Await(s500.GetFeaturedBooksAsync(5)).Message, "GetFeaturedBooksAsync 500 → ServerMessage");

        var (sNet, _, _, _, _) = NewService(_ => throw new HttpRequestException("offline"));
        Eq(ApiFailure.NetworkMessage, Await(sNet.GetLowStockBooksAsync(3)).Message, "GetLowStockBooksAsync mất mạng → NetworkMessage");
        Eq(ApiFailure.NetworkMessage, Await(sNet.GetFeaturedBooksAsync(5)).Message, "GetFeaturedBooksAsync mất mạng → NetworkMessage");

        // Tích hợp LibrarianDashboardViewModel & ReaderDashboardViewModel không đổi ViewModel
        var libSession = new DemoSessionContext();
        libSession.SignIn(new AuthenticatedUser("2", "Nguyễn Thị Lan", "lan@libero.local", UiRole.Librarian));
        var libVm = new LibrarianDashboardViewModel(libSvc, new MockLoanService(), new MockReservationService(), libSession, new V.FakeNav(), MockClock.Instance);
        V.WaitIdle(() => libVm.IsLoading);
        Eq(2, libVm.LowStockBooks.Count, "LibrarianDashboardViewModel nạp LowStockBooks từ API");
        Eq("Sách Hết Hàng", libVm.LowStockBooks[0].Title, "LibrarianDashboardViewModel hiển thị đúng tên sách sắp hết");

        var readerSession = new DemoSessionContext();
        readerSession.SignIn(new AuthenticatedUser("3", "Lê Minh Anh", "anh@libero.local", UiRole.Reader));
        var readerVm = new ReaderDashboardViewModel(readerSvc, new MockLoanService(), new MockReservationService(), readerSession, new V.FakeNav(), MockClock.Instance);
        V.WaitIdle(() => readerVm.IsLoading);
        Eq(3, readerVm.FeaturedBooks.Count, "ReaderDashboardViewModel nạp FeaturedBooks từ NewArrivals của API");
        Eq("Sách Mới 1", readerVm.FeaturedBooks[0].Title, "ReaderDashboardViewModel hiển thị đúng sách mới nhập");
    }

    private static void InventoryStatsMappingAndErrors()
    {
        Group("FE-203 · GetStockSummaryAsync gọi GET /api/books/inventory/stats + TotalCount");

        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/books/inventory/stats")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new InventoryStatsDto
                {
                    TotalCopies = 25,
                    AvailableCopies = 16,
                    BorrowedOrReservedCopies = 6,
                    DamagedCopies = 2,
                    LostCopies = 1
                }));
            }

            if (req.RequestUri.AbsolutePath == "/api/books/search")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
                {
                    Items = [SampleBookDto(id: 1, title: "A")],
                    Page = 1,
                    PageSize = 1,
                    TotalCount = 12
                }));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Not found" }));
        });

        var ok = Await(svc.GetStockSummaryAsync());
        Check(ok.Success && ok.Value is not null, "GetStockSummaryAsync thành công");
        Eq(12, ok.Value!.TotalTitles, "TotalTitles lấy từ TotalCount của search?page=1&pageSize=1");
        Eq(25, ok.Value.TotalCopies, "TotalCopies map từ InventoryStatsDto");
        Eq(16, ok.Value.AvailableCopies, "AvailableCopies map từ InventoryStatsDto");
        Eq(6, ok.Value.BorrowedCopies, "BorrowedCopies nhận BorrowedOrReservedCopies");
        Eq(0, ok.Value.ReservedCopies, "ReservedCopies = 0 (đã gộp vào BorrowedCopies)");
        Eq(3, ok.Value.UnavailableCopies, "UnavailableCopies = DamagedCopies + LostCopies");
        Eq(2, stub.Requests.Count, "gọi đúng 2 request: /inventory/stats và /search");
        Eq("/api/books/inventory/stats", stub.Requests[0].RequestUri!.PathAndQuery, "request đầu là inventory/stats");
        Eq("/api/books/search?page=1&pageSize=1", stub.Requests[1].RequestUri!.PathAndQuery, "request hai lấy TotalCount");

        // 401/403 từ inventory/stats dừng ngay, không gọi thêm search.
        var (forbiddenSvc, _, _, toasts403, stub403) = NewService(_ =>
            Task.FromResult(JsonResponse(HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Bạn không có quyền thực hiện thao tác này." })));
        var r403 = Await(forbiddenSvc.GetStockSummaryAsync());
        Check(!r403.Success && stub403.Requests.Count == 1 && toasts403.Shown.Count == 1,
            "403 ở inventory/stats → Fail ngay, không gọi tiếp search");

        var (unauthSvc, session401, tokens401, _, stub401) = NewService(_ =>
            Task.FromResult(JsonResponse(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "Hết phiên." })));
        var r401 = Await(unauthSvc.GetStockSummaryAsync());
        Check(!r401.Success && stub401.Requests.Count == 1 && !session401.IsSignedIn && tokens401.Token is null,
            "401 ở inventory/stats → Fail, xóa token và đăng xuất");

        // 500 ở lượt search cũng trả Fail rõ ràng.
        var (searchErrSvc, _, _, _, _) = NewService(req =>
            req.RequestUri!.AbsolutePath == "/api/books/inventory/stats"
                ? Task.FromResult(JsonResponse(HttpStatusCode.OK, new InventoryStatsDto
                {
                    TotalCopies = 1,
                    AvailableCopies = 1,
                    BorrowedOrReservedCopies = 0,
                    DamagedCopies = 0,
                    LostCopies = 0
                }))
                : Task.FromResult(JsonResponse(HttpStatusCode.InternalServerError, new ApiError { Status = 500, Message = "err" })));
        var r500 = Await(searchErrSvc.GetStockSummaryAsync());
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "500 ở search TotalCount → Fail");

        var (netSvc, _, _, _, _) = NewService(_ => throw new HttpRequestException("mất mạng"));
        var rNet = Await(netSvc.GetStockSummaryAsync());
        Check(!rNet.Success && rNet.Message == ApiFailure.NetworkMessage, "mất mạng ở GetStockSummaryAsync → Fail");
    }

    // ---------- Cờ cấu hình & ViewModel ----------

    private static void CatalogFlagSelection()
    {
        Group("FE-201 · Cờ Api:UseCatalog chọn MockBookService hay ApiBookService");

        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, new InMemoryTokenStore());

        var off = ApiOptions.Load(null);
        var pickedOff = ServiceSelector.Pick<IBookService>(
            "Catalog/Books", off.UseCatalog || off.UseBooks, () => new MockBookService(), () => new ApiBookService(client),
            flags: "Api:UseCatalog hoặc Api:UseBooks");
        Check(pickedOff is MockBookService, "tắt cờ Api:UseCatalog → dùng MockBookService");

        var on = ApiOptions.Load(null, n => n == "Api__UseCatalog" ? "true" : null);
        var pickedOn = ServiceSelector.Pick<IBookService>(
            "Catalog/Books", on.UseCatalog || on.UseBooks, () => new MockBookService(), () => new ApiBookService(client),
            flags: "Api:UseCatalog hoặc Api:UseBooks");
        Check(pickedOn is ApiBookService, "bật cờ Api:UseCatalog → dùng ApiBookService");
    }

    private static void ViewModelsWithApiBookService()
    {
        Group("FE-201 · Các ViewModel hoạt động ổn định khi bật ApiBookService");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "22520212";

        var failSearch = false;
        var allCategoryBooks = Enumerable.Range(1, 6)
            .Select(i => SampleBookDto(id: i, title: $"Sách CNTT {i}"))
            .ToArray();

        var failDetail = false;
        var dashboardRole = ContractRole.Reader;
        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

            if (req.RequestUri.AbsolutePath == "/api/dashboard")
            {
                var dash = dashboardRole == ContractRole.Reader
                    ? new DashboardDto
                    {
                        Role = ContractRole.Reader,
                        Reader = new ReaderDashboardDto
                        {
                            ActiveLoanCount = 0, MaxLoans = 5, ActiveReservationCount = 0, UnpaidFineAmount = 0m,
                            DueSoonLoans = [], NewArrivals = allCategoryBooks.Take(5).ToArray()
                        }
                    }
                    : new DashboardDto
                    {
                        Role = ContractRole.Librarian,
                        Librarian = new LibrarianDashboardDto
                        {
                            BorrowsToday = 1, ReturnsToday = 0, PendingReservationCount = 0, OverdueLoanCount = 0,
                            PendingReservations = [], LowStockBooks = [SampleBookDto(id: 77, title: "Kinh tế học vi mô", category: "Kinh tế", totalCopies: 4, availableCopies: 1, status: BookAvailabilityStatus.Limited)]
                        }
                    };
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, dash));
            }

            if (req.RequestUri.AbsolutePath == "/api/books/inventory/stats")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new InventoryStatsDto
                {
                    TotalCopies = 18,
                    AvailableCopies = 11,
                    BorrowedOrReservedCopies = 5,
                    DamagedCopies = 1,
                    LostCopies = 1
                }));
            }

            if (req.RequestUri.AbsolutePath == "/api/books/77")
            {
                if (failDetail)
                    return Task.FromResult(JsonResponse(HttpStatusCode.InternalServerError, new ApiError { Status = 500, Message = "boom" }));

                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                    id: 77,
                    title: "Kinh tế học vi mô",
                    category: "Kinh tế",
                    totalCopies: 4,
                    availableCopies: 1,
                    status: BookAvailabilityStatus.Limited,
                    publisher: "NXB Đại học Kinh tế",
                    price: 92_000m,
                    shelfLocation: "Tầng 2 · K3",
                    description: "Giáo trình vi mô.")));
            }

            if (req.RequestUri.AbsolutePath == "/api/books/999")
                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy đầu sách." }));

            if (failSearch)
                return Task.FromResult(JsonResponse(HttpStatusCode.InternalServerError, new ApiError { Status = 500, Message = "boom" }));

            var q = ParseQuery(req.RequestUri);
            var page = int.Parse(q["page"]);
            var pageSize = int.Parse(q["pageSize"]);
            var source = q.ContainsKey("categoryId") && q["categoryId"] == "7"
                ? [SampleBookDto(id: 77, title: "Kinh tế học vi mô", category: "Kinh tế", totalCopies: 4, availableCopies: 1, status: BookAvailabilityStatus.Limited)]
                : allCategoryBooks;

            var slice = source.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = slice,
                Page = page,
                PageSize = pageSize,
                TotalCount = source.Length
            }));
        });

        var browse = new BrowseBooksViewModel(svc, new V.FakeNav(), null);
        V.WaitFor(() => !browse.IsLoading);

        Check(!browse.HasError && browse.Categories.Count == 3 && browse.Books.Count == 4, "BrowseBooksViewModel tải xong thể loại và trang 1 từ API");
        Eq("1", browse.Books[0].Id, "VM nhận Book id='1'");
        Eq(4, browse.Books[0].AvailableCopies, "VM nhận AvailableCopies=4");
        Eq("6 đầu sách", browse.ResultText, "VM hiển thị TotalCount");

        // Đang ở trang 2, đổi sang thể loại "Kinh tế" chỉ có 1 sách → tự về trang 1, không hiện rỗng
        browse.CurrentPage = 2;
        V.WaitFor(() => !browse.IsLoading && browse.CurrentPage == 2 && browse.Books.Count == 2);
        browse.SelectedCategory = browse.Categories.First(c => c.Title == "Kinh tế");
        V.WaitFor(() => !browse.IsLoading && browse.Books.Count == 1 && browse.Books[0].Id == "77");
        Check(browse.CurrentPage == 1 && browse.Books[0].Title == "Kinh tế học vi mô" && browse.Books[0].StockStatus == StockStatus.Limited,
            "VM lọc theo thể loại gửi categoryId=7 và hiển thị kết quả mới");

        // Lỗi 500 → HasError + không coi là rỗng; Thử lại → phục hồi
        failSearch = true;
        browse.RetryCommand.Execute(null);
        V.WaitFor(() => !browse.IsLoading && browse.HasError);
        Check(browse.HasError && browse.ErrorMessage == ApiFailure.ServerMessage && !browse.IsEmpty,
            "API lỗi 500 → VM hiện trạng thái lỗi, không hiện EmptyState");

        failSearch = false;
        browse.RetryCommand.Execute(null);
        V.WaitFor(() => !browse.IsLoading && !browse.HasError && browse.Books.Count == 1);
        Check(!browse.HasError && browse.Books.Count == 1, "bấm Thử lại sau khi API phục hồi → tải lại thành công");
        Check(stub.Requests.Count >= 4, "đã gửi đúng các HTTP request qua ApiClient");

        // ManageBooksViewModel tải được danh sách và thống kê toàn kho từ API.
        var manage = new ManageBooksViewModel(svc, new CsvBookExportService(), new V.FakeFiles(), new V.FakeToasts(), new V.FakeNav(), new V.FakeDialogs());
        V.WaitFor(() => !manage.IsLoading);
        Check(!manage.HasError && manage.Books.Count == 6 && manage.TitlesText == "6"
            && manage.TotalCopiesText == "18" && manage.AvailableCopiesText == "11" &&manage.InUseCopiesText == "5",
            "ManageBooksViewModel tải được danh sách + 4 thẻ thống kê kho từ API");

        dashboardRole = ContractRole.Reader;
        var readerDash = new ReaderDashboardViewModel(svc, new MockLoanService(), new MockReservationService(), new V.FakeSession(), new V.FakeNav());
        V.WaitFor(() => !readerDash.IsLoading);
        Check(!readerDash.HasError && readerDash.FeaturedBooks.Count > 0, "ReaderDashboardViewModel không lỗi khi bật ApiBookService");

        dashboardRole = ContractRole.Librarian;
        var librarianDash = new LibrarianDashboardViewModel(svc, new MockLoanService(), new MockReservationService(), new V.FakeSession(), new V.FakeNav());
        V.WaitFor(() => !librarianDash.IsLoading);
        Check(!librarianDash.HasError, "LibrarianDashboardViewModel không lỗi khi bật ApiBookService");

        var detailLoaded = new BookDetailViewModel(svc, new MockReservationService(), new MockFavoriteService(), new V.FakeSession(), new V.FakeDialogs(), new V.FakeToasts(), new V.FakeNav(), "77");
        V.WaitFor(() => !detailLoaded.IsLoading);
        Check(!detailLoaded.HasError && !detailLoaded.IsNotFound && detailLoaded.Book is not null,
            "BookDetailViewModel tải chi tiết sách 77 từ GET /api/books/{id}");
        Eq("NXB Đại học Kinh tế", detailLoaded.Book?.Publisher, "BookDetailViewModel nhận Publisher từ API");
        Eq("Tầng 2 · K3", detailLoaded.Book?.Shelf, "BookDetailViewModel nhận Shelf từ API");
        Eq("Giáo trình vi mô.", detailLoaded.Book?.Description, "BookDetailViewModel nhận Description từ API");

        var detailNotFound = new BookDetailViewModel(svc, new MockReservationService(), new MockFavoriteService(), new V.FakeSession(), new V.FakeDialogs(), new V.FakeToasts(), new V.FakeNav(), "999");
        V.WaitFor(() => !detailNotFound.IsLoading);
        Check(!detailNotFound.HasError && detailNotFound.IsNotFound,
            "BookDetailViewModel nhận 404 → IsNotFound (không hiện lỗi mạng)");

        failDetail = true;
        var detailError = new BookDetailViewModel(svc, new MockReservationService(), new MockFavoriteService(), new V.FakeSession(), new V.FakeDialogs(), new V.FakeToasts(), new V.FakeNav(), "77");
        V.WaitFor(() => !detailError.IsLoading);
        Check(detailError.HasError && !detailError.IsNotFound && detailError.ErrorMessage == ApiFailure.ServerMessage,
            "BookDetailViewModel nhận 500 → HasError kèm thông báo chung");
        failDetail = false;

        var editBook = new AddEditBookViewModel(svc, new V.FakeFiles(), new V.FakeToasts(), new V.FakeNav(), "77");
        V.WaitFor(() => !editBook.IsLoading);
        Check(!editBook.HasError && editBook.BookTitle == "Kinh tế học vi mô" && editBook.Floor == "Tầng 2" && editBook.Shelf == "K3",
            "AddEditBookViewModel nạp chi tiết sách từ GET /api/books/{id}");
    }

    private static void LookupEndpointsMappingAndErrors()
    {
        Group("FE-203 · GetBookByCodeAsync & FindCopyAsync gọi GET /api/books/lookup");

        var (svc, _, _, toasts, stub) = NewService(req =>
        {
            var pathAndQuery = req.RequestUri!.PathAndQuery;
            if (pathAndQuery.Contains("isbn=978-604-0-00101-1"))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new BookLookupResultDto
                {
                    Book = SampleBookDetailDto(id: 42, title: "Sách Lookup", shelfLocation: "Tầng 3 · A5", publisher: "NXB Trẻ"),
                    Copy = null
                }));
            }

            if (pathAndQuery.Contains("barcode=LB-000101"))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new BookLookupResultDto
                {
                    Book = SampleBookDetailDto(id: 42, title: "Sách Lookup", shelfLocation: "Tầng 3 · A5"),
                    Copy = new BookCopyDto
                    {
                        BookCopyId = 9,
                        BookId = 42,
                        Barcode = "LB-000101",
                        ConditionStatus = ContractCopyCondition.MinorDamage,
                        Status = ContractCopyStatus.Withdrawn
                    }
                }));
            }

            if (pathAndQuery.Contains("boom"))
                return Task.FromResult(JsonResponse(HttpStatusCode.InternalServerError, new ApiError { Status = 500, Message = "err" }));

            if (pathAndQuery.Contains("isbn=---"))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.BadRequest, new ApiError
                {
                    Status = 400,
                    Code = ApiErrorCodes.ValidationFailed,
                    Message = "Dữ liệu không hợp lệ.",
                    FieldErrors = new Dictionary<string, string[]> { ["Isbn"] = ["ISBN không hợp lệ."] }
                }));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy." }));
        });

        var blankIsbn = Await(svc.GetBookByCodeAsync("   "));
        Check(blankIsbn.Success && blankIsbn.Value is null && stub.Requests.Count == 0,
            "GetBookByCodeAsync chuỗi trắng → Ok(null), không gọi HTTP");

        var foundIsbn = Await(svc.GetBookByCodeAsync(" 978-604-0-00101-1 "));
        Check(foundIsbn.Success && foundIsbn.Value?.Id == "42" && foundIsbn.Value.Publisher == "NXB Trẻ",
            "GetBookByCodeAsync → Book đầy đủ từ BookLookupResultDto");
        Eq("/api/books/lookup?isbn=978-604-0-00101-1", stub.Requests[0].RequestUri!.PathAndQuery, "route lookup theo ISBN");

        var missingIsbn = Await(svc.GetBookByCodeAsync("978-0-00-000000-0"));
        Check(missingIsbn.Success && missingIsbn.Value is null, "GetBookByCodeAsync nhận 404 → Ok(null)");

        var notAnIsbn = Await(svc.GetBookByCodeAsync("---"));
        Check(notAnIsbn.Success && notAnIsbn.Value is null,
            "GetBookByCodeAsync chuỗi không phải ISBN (server 400) → Ok(null) để vào luồng 'chưa có, tạo mới'");

        var errIsbn = Await(svc.GetBookByCodeAsync("boom"));
        Check(!errIsbn.Success && errIsbn.Message == ApiFailure.ServerMessage, "GetBookByCodeAsync nhận 500 → Fail");

        stub.Requests.Clear();
        toasts.Shown.Clear();
        var blankBarcode = Await(svc.FindCopyAsync(" "));
        Check(blankBarcode.Success && blankBarcode.Value is null && stub.Requests.Count == 0,
            "FindCopyAsync chuỗi trắng → Ok(null), không gọi HTTP");

        var foundCopy = Await(svc.FindCopyAsync(" LB-000101 "));
        Check(foundCopy.Success && foundCopy.Value is not null
            && foundCopy.Value.Barcode == "LB-000101"
            && foundCopy.Value.Copy.BookId == "42"
            && foundCopy.Value.Copy.Status == CopyStatus.Unavailable
            && foundCopy.Value.Copy.Condition == CopyCondition.Good
            && foundCopy.Value.Copy.Location == "Tầng 3 · A5",
            "FindCopyAsync ánh xạ BookCopy (Withdrawn → Unavailable, MinorDamage → Good, Location)");
        Eq("/api/books/lookup?barcode=LB-000101", stub.Requests[0].RequestUri!.PathAndQuery, "route lookup theo Barcode");

        var missingCopy = Await(svc.FindCopyAsync("LB-MISSING"));
        Check(missingCopy.Success && missingCopy.Value is null, "FindCopyAsync nhận 404 → Ok(null)");
    }

    private static void CreateUpdateAndAddCopiesMappingAndErrors()
    {
        Group("FE-203 · AddBookAsync, UpdateBookAsync, AddCopiesAsync gọi POST/PUT /api/books");

        var categoryCalls = 0;
        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/categories")
            {
                categoryCalls++;
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));
            }

            if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath == "/api/books")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.Created, SampleBookDetailDto(
                    id: 101,
                    title: "Sách Mới",
                    category: "Chủ đề Mới",
                    totalCopies: 3,
                    availableCopies: 3)));
            }

            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/101")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                    id: 101,
                    title: "Sách Cũ",
                    category: "Kinh tế",
                    publisher: "NXB Giáo Dục",
                    year: 2021,
                    price: 85_000m,
                    callNumber: "330 ECO",
                    shelfLocation: "Tầng 1 · K1",
                    description: "Giữ nguyên mô tả.",
                    isActive: false,
                    totalCopies: 3,
                    availableCopies: 3)));
            }

            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/books/101")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                    id: 101,
                    title: "Sách Đã Sửa",
                    category: "Kinh tế",
                    totalCopies: 5,
                    availableCopies: 5)));
            }

            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/404")
                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không thấy" }));

            return Task.FromResult(JsonResponse(HttpStatusCode.Conflict, new ApiError
            {
                Status = 409,
                Code = ApiErrorCodes.DuplicateIsbn,
                Message = "ISBN đã tồn tại trong hệ thống."
            }));
        });

        Await(svc.GetCategoriesAsync());
        Eq(1, categoryCalls, "tải trước cache thể loại");

        var draftNoBarcode = new BookDraft("Sách A", "TG A", "978-604-9-11111-1", "CNTT", "", 0, 50_000m, "", "Tầng 1 · A1", "", 2, null);
        var noBarcodeRes = Await(svc.AddBookAsync(draftNoBarcode));
        Check(!noBarcodeRes.Success && noBarcodeRes.Message!.Contains("mã vạch") && stub.Requests.Count == 1,
            "AddBookAsync thiếu StartBarcode → Fail không gửi HTTP");

        var draftCreate = draftNoBarcode with { StartBarcode = " LB-000501 " };
        var created = Await(svc.AddBookAsync(draftCreate));
        Check(created.Success && created.Value?.Id == "101", "AddBookAsync thành công trả Book");
        var createPayload = JsonSerializer.Deserialize<CreateBookRequest>(stub.RequestBodies[^1]!, Web)!;
        Check(createPayload.PublishYear is null
            && createPayload.Publisher is null
            && createPayload.CopyCount == 2
            && createPayload.StartBarcode == "LB-000501"
            && createPayload.InitialCondition == ContractCopyCondition.Good,
            "AddBookAsync map Year=0 → PublishYear=null, Publisher rỗng → null, StartBarcode trim");

        Await(svc.GetCategoriesAsync());
        Eq(2, categoryCalls, "AddBookAsync xóa cache thể loại để nạp thể loại mới tạo (D-06)");

        var badUpdateId = Await(svc.UpdateBookAsync("abc", draftCreate));
        Check(!badUpdateId.Success, "UpdateBookAsync id sai → Fail");

        var updateWithoutBarcode = Await(svc.UpdateBookAsync("101", draftNoBarcode));
        Check(!updateWithoutBarcode.Success, "UpdateBookAsync Copies > 0 thiếu StartBarcode → Fail");

        var draftEdit = draftNoBarcode with { Title = "Sách Đã Sửa", Copies = 0 };
        var updated = Await(svc.UpdateBookAsync("101", draftEdit));
        Check(updated.Success && updated.Value?.Title == "Sách Đã Sửa", "UpdateBookAsync Copies=0 không đòi StartBarcode");
        var updatePayload = JsonSerializer.Deserialize<UpdateBookRequest>(stub.RequestBodies[^1]!, Web)!;
        Check(!updatePayload.IsActive && updatePayload.AdditionalCopies == 0 && updatePayload.StartBarcode is null,
            "UpdateBookAsync giữ nguyên IsActive hiện tại (sách đang ẩn không tự hiện lại), AdditionalCopies=0, StartBarcode=null");

        var requestsBefore404 = stub.Requests.Count;
        var update404 = Await(svc.UpdateBookAsync("404", draftEdit));
        Check(!update404.Success && stub.Requests.Skip(requestsBefore404).All(r => r.Method == HttpMethod.Get),
            "UpdateBookAsync không đọc được sách (404) → Fail và không gửi PUT");

        var addCopiesMissingBarcode = Await(svc.AddCopiesAsync("101", 2));
        Check(!addCopiesMissingBarcode.Success, "AddCopiesAsync 3 tham số thiếu StartBarcode → Fail rõ ràng");

        var addCopiesZero = Await(svc.AddCopiesAsync("101", 0, "LB-000700"));
        Check(!addCopiesZero.Success, "AddCopiesAsync copies < 1 → Fail");

        var addCopies404 = Await(svc.AddCopiesAsync("404", 2, "LB-000700"));
        Check(!addCopies404.Success && addCopies404.Message == "Không tìm thấy sách.", "AddCopiesAsync 404 → Fail");

        var addedCopies = Await(svc.AddCopiesAsync("101", 2, " LB-000701 "));
        Check(addedCopies.Success && addedCopies.Value?.TotalCopies == 5, "AddCopiesAsync gọi GET + PUT cập nhật bản sao");
        var addCopiesPayload = JsonSerializer.Deserialize<UpdateBookRequest>(stub.RequestBodies[^1]!, Web)!;
        Check(!addCopiesPayload.IsActive
            && addCopiesPayload.Title == "Sách Cũ"
            && addCopiesPayload.AdditionalCopies == 2
            && addCopiesPayload.StartBarcode == "LB-000701",
            "AddCopiesAsync giữ nguyên metadata + IsActive từ GET rồi gửi AdditionalCopies và StartBarcode");
    }

    private static void AddEditBookViewModelRejectsBadIsbnAndPrice()
    {
        Group("SYS-DF05 · AddEditBookViewModel kiểm tra ISBN và giá trước khi gửi");
        MockDataSeed.Reset();

        var (svc, _, _, toasts, stub) = NewService(req => Task.FromResult(
            req.RequestUri!.AbsolutePath == "/api/categories"
                ? JsonResponse(HttpStatusCode.OK, SampleCategories())
                : JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Not found" })));

        var vm = new AddEditBookViewModel(svc, new V.FakeFiles(), toasts, new V.FakeNav(), editingBookId: null);
        V.WaitFor(() => !vm.IsLoading);
        vm.BookTitle = "Sách";
        vm.Author = "Tác giả";
        vm.SelectedCategory = "Công nghệ thông tin";
        vm.StartBarcode = "LB-009001";

        vm.Isbn = "ABC-123";
        vm.PriceText = "12.50";
        vm.SaveCommand.Execute(null);
        Check(vm.IsbnError.Length > 0, "ISBN sai định dạng bị chặn tại client");
        Check(vm.PriceError.Length > 0, "Giá '12.50' bị báo lỗi, không bị hiểu thành 1250");
        Check(!stub.Requests.Any(r => r.Method == HttpMethod.Post), "Không gọi POST khi dữ liệu sai");

        foreach (var price in new[] { "120000", "120.000", "1,200,000", "120 000" })
        {
            vm.Isbn = "ABC-123"; // giữ một lỗi để không gửi đi
            vm.PriceText = price;
            vm.SaveCommand.Execute(null);
            Check(vm.PriceError.Length == 0, $"Giá '{price}' hợp lệ");
        }
    }

    private static void AddEditBookViewModelWithApiBookService()
    {
        Group("FE-203 · AddEditBookViewModel thêm/sửa/nhập bản sao với StartBarcode qua ApiBookService");
        MockDataSeed.Reset();

        var step = 0;
        var (svc, _, _, toasts, stub) = NewService(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

            if (req.Method == HttpMethod.Get && req.RequestUri!.PathAndQuery.StartsWith("/api/books/lookup", StringComparison.Ordinal))
            {
                if (req.RequestUri.Query.Contains("978-604-9-99999-1"))
                    return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Not found" }));

                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new BookLookupResultDto
                {
                    Book = SampleBookDetailDto(id: 88, title: "Sách Có Sẵn", category: "Kinh tế", totalCopies: 2, availableCopies: 2),
                    Copy = null
                }));
            }

            if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath == "/api/books")
            {
                step++;
                if (step == 1)
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.BadRequest, new ApiError
                    {
                        Status = 400,
                        Code = ApiErrorCodes.ValidationFailed,
                        Message = "Dữ liệu không hợp lệ.",
                        FieldErrors = new Dictionary<string, string[]>
                        {
                            ["StartBarcode"] = ["Mã vạch bắt đầu không hợp lệ từ server."]
                        }
                    }));
                }

                return Task.FromResult(JsonResponse(HttpStatusCode.Created, SampleBookDetailDto(id: 102, title: "Sách Tạo Từ VM", totalCopies: 2, availableCopies: 2)));
            }

            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/88")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(id: 88, title: "Sách Có Sẵn", category: "Kinh tế", totalCopies: 2, availableCopies: 2)));

            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/books/88")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(id: 88, title: "Sách Có Sẵn", category: "Kinh tế", totalCopies: 5, availableCopies: 5)));

            return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Not found" }));
        });

        var nav = new TrackingNav();
        var vm = new AddEditBookViewModel(svc, new V.FakeFiles(), toasts, nav, editingBookId: null);
        V.WaitFor(() => !vm.IsLoading);

        vm.Isbn = "978-604-9-99999-1";
        vm.LookupCommand.Execute(null);
        V.WaitFor(() => vm.HasLookupNote);
        Check(!vm.IsExistingMatch && vm.LookupKind == BadgeKind.Info, "Tra cứu ISBN mới → chưa có trong hệ thống");

        vm.BookTitle = "Sách Tạo Từ VM";
        vm.Author = "Tác giả VM";
        vm.SelectedCategory = "Công nghệ thông tin";
        vm.CopiesText = "2";

        // Thiếu StartBarcode → chặn ở client bằng BarcodeError, không gọi POST.
        vm.SaveCommand.Execute(null);
        Check(vm.BarcodeError.Length > 0 && !stub.Requests.Any(r => r.Method == HttpMethod.Post),
            "AddEditBookViewModel bắt thiếu StartBarcode tại client");

        // Server trả 400 FieldErrors.StartBarcode → hiện ngay cạnh ô StartBarcode.
        vm.StartBarcode = "INVALID";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => vm.BarcodeError.Contains("không hợp lệ từ server"));
        Check(vm.BarcodeError == "Mã vạch bắt đầu không hợp lệ từ server.",
            "AddEditBookViewModel hiển thị FieldErrors.StartBarcode từ API");

        // Đổi StartBarcode hợp lệ → POST thành công và GoBack.
        vm.StartBarcode = "LB-002001";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => nav.BackCount > 0);
        Eq(1, nav.BackCount, "AddEditBookViewModel tạo sách thành công qua API và quay lại");

        // Nhánh tra cứu thấy ISBN trùng → nhập thêm bản sao kèm StartBarcode → gọi PUT /api/books/88.
        var vmAddCopies = new AddEditBookViewModel(svc, new V.FakeFiles(), toasts, new V.FakeNav(), editingBookId: null);
        V.WaitFor(() => !vmAddCopies.IsLoading);
        vmAddCopies.Isbn = "978-604-0-00101-1";
        vmAddCopies.LookupCommand.Execute(null);
        V.WaitFor(() => vmAddCopies.IsExistingMatch);
        vmAddCopies.CopiesText = "3";
        vmAddCopies.StartBarcode = "LB-002101";
        vmAddCopies.SaveCommand.Execute(null);
        V.WaitFor(() => stub.Requests.Any(r => r.Method == HttpMethod.Put && r.RequestUri!.AbsolutePath == "/api/books/88"));
        var putBody = JsonSerializer.Deserialize<UpdateBookRequest>(stub.RequestBodies[^1]!, Web)!;
        Check(putBody.AdditionalCopies == 3 && putBody.StartBarcode == "LB-002101",
            "AddEditBookViewModel nhánh thêm bản sao gọi PUT /api/books/{id} kèm StartBarcode");

        // Chế độ sửa giữ Copies = 0, không nhập StartBarcode → vẫn lưu hợp lệ.
        var vmEditZero = new AddEditBookViewModel(svc, new V.FakeFiles(), toasts, new V.FakeNav(), editingBookId: "88");
        V.WaitFor(() => !vmEditZero.IsLoading);
        vmEditZero.SaveCommand.Execute(null);
        V.WaitFor(() => stub.Requests.Count(r => r.Method == HttpMethod.Put && r.RequestUri!.AbsolutePath == "/api/books/88") >= 2);
        var putZeroBody = JsonSerializer.Deserialize<UpdateBookRequest>(stub.RequestBodies[^1]!, Web)!;
        Check(putZeroBody.AdditionalCopies == 0 && putZeroBody.StartBarcode is null,
            "AddEditBookViewModel chế độ sửa với Copies=0 không yêu cầu StartBarcode");
    }

    private static void UploadCoverMappingAndErrors()
    {
        Group("BE-210 · ApiBookService.UploadCoverAsync & phân giải CoverImageUrl");

        var tempFiles = new List<string>();
        string TempImage(string fileName, byte[] bytes)
        {
            var path = Path.Combine(Path.GetTempPath(), $"libero-test-{Guid.NewGuid():N}-{fileName}");
            File.WriteAllBytes(path, bytes);
            tempFiles.Add(path);
            return path;
        }

        try
        {
            byte[] pngPayload = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
            byte[] jpgPayload = [0xFF, 0xD8, 0xFF, 0xE0, 5, 6];
            byte[] webpPayload = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 7, 8];

            var (svc, _, _, _, stub) = NewService(req =>
            {
                if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath == "/api/books/42/cover")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 42,
                        coverUrl: "/covers/book-42-uploaded.webp")));
                }

                if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/42")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 42,
                        coverUrl: "/covers/book-42-uploaded.webp")));
                }

                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy đầu sách." }));
            });

            // 1. Upload JPG/PNG/WEBP hợp lệ gửi đúng multipart trường "file", Bearer token, và phân giải URL tương đối.
            var pngPath = TempImage("cover.png", pngPayload);
            var okPng = Await(svc.UploadCoverAsync("42", pngPath));
            Check(okPng.Success && okPng.Value is not null, "UploadCoverAsync PNG thành công");
            Eq("http://localhost:5080/covers/book-42-uploaded.webp", okPng.Value!.CoverImagePath,
                "CoverImageUrl tương đối (/covers/...) được phân giải theo BaseAddress để BookCover tải được");
            Eq(HttpMethod.Post, stub.Requests[0].Method, "dùng POST");
            Eq("http://localhost:5080/api/books/42/cover", stub.Requests[0].RequestUri?.ToString(), "đúng route api/books/{id}/cover");
            Eq("jwt-reader", stub.Requests[0].Headers.Authorization?.Parameter, "gắn Bearer token");
            Eq("multipart/form-data", stub.RequestMediaTypes[0], "Content-Type multipart/form-data");
            var pngPart = AssertSinglePart(stub.RequestMultipartParts[0]);
            Eq("file", pngPart.Name, "tên trường form là 'file'");
            Check(pngPart.FileName?.EndsWith("cover.png", StringComparison.Ordinal) == true, "giữ tên file gốc");
            Eq("image/png", pngPart.MediaType, "MediaType image/png");
            Check(pngPart.Bytes.SequenceEqual(pngPayload), "gửi nguyên vẹn byte ảnh PNG");

            var jpgPath = TempImage("cover.jpeg", jpgPayload);
            Check(Await(svc.UploadCoverAsync("42", jpgPath)).Success, "UploadCoverAsync JPEG thành công");
            Eq("image/jpeg", AssertSinglePart(stub.RequestMultipartParts[^1]).MediaType, "MediaType .jpeg → image/jpeg");

            var webpPath = TempImage("cover.webp", webpPayload);
            Check(Await(svc.UploadCoverAsync("42", webpPath)).Success, "UploadCoverAsync WEBP thành công");
            Eq("image/webp", AssertSinglePart(stub.RequestMultipartParts[^1]).MediaType, "MediaType .webp → image/webp");

            // GetBookAsync cũng phân giải đường dẫn tương đối /covers/...
            var detailRel = Await(svc.GetBookAsync("42"));
            Eq("http://localhost:5080/covers/book-42-uploaded.webp", detailRel.Value?.CoverImagePath,
                "GetBookAsync phân giải CoverImageUrl tương đối");

            // 2. Kiểm tra đầu vào phía client trước khi gửi HTTP.
            stub.Requests.Clear();
            Check(!Await(svc.UploadCoverAsync("abc", pngPath)).Success, "id sai → Fail");
            Check(!Await(svc.UploadCoverAsync("42", "")).Success, "đường dẫn rỗng → Fail");
            Check(!Await(svc.UploadCoverAsync("42", Path.Combine(Path.GetTempPath(), "khong-ton-tai-libero.png"))).Success,
                "tệp không tồn tại → Fail");

            var gifPath = TempImage("anim.gif", pngPayload);
            Check(!Await(svc.UploadCoverAsync("42", gifPath)).Success, "đuôi .gif bị từ chối ở client");

            var emptyPath = TempImage("empty.png", []);
            Check(!Await(svc.UploadCoverAsync("42", emptyPath)).Success, "tệp 0 byte bị từ chối ở client");

            var oversized = TempImage("huge.jpg", new byte[ValidationLimits.CoverImageMaxBytes + 1]);
            var oversizedRes = Await(svc.UploadCoverAsync("42", oversized));
            Check(!oversizedRes.Success && oversizedRes.Message!.Contains("5 MB", StringComparison.Ordinal),
                "tệp > 5 MB bị từ chối ở client với thông báo BR-22");
            Eq(0, stub.Requests.Count, "tất cả kiểm tra đầu vào không gửi request lên API");

            // 3. Ánh xạ lỗi từ server (400 FieldErrors, 401, 403, 403 ACCOUNT_LOCKED, 404, 500, mất mạng).
            var (s400, _, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.BadRequest, new ApiError
            {
                Status = 400,
                Code = ApiErrorCodes.ValidationFailed,
                Message = "Ảnh vượt quá 5 MB.",
                FieldErrors = new Dictionary<string, string[]> { ["File"] = ["Ảnh vượt quá 5 MB."] }
            })));
            var r400 = Await(s400.UploadCoverAsync("42", pngPath));
            Check(!r400.Success && r400.ErrorCode == ApiErrorCodes.ValidationFailed && r400.FieldErrors?["File"][0] == "Ảnh vượt quá 5 MB.",
                "UploadCoverAsync 400 giữ FieldErrors.File");

            var (s401, sess401, tok401, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "401" })));
            Check(!Await(s401.UploadCoverAsync("42", pngPath)).Success && !sess401.IsSignedIn && tok401.Token is null,
                "UploadCoverAsync 401 → Fail và đăng xuất");

            var (sLocked, sessLocked, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.Forbidden, new ApiError { Status = 403, Code = ApiErrorCodes.AccountLocked, Message = "Khóa" })));
            var rLocked = Await(sLocked.UploadCoverAsync("42", pngPath));
            Check(!rLocked.Success && rLocked.ErrorCode == ApiErrorCodes.AccountLocked && !sessLocked.IsSignedIn,
                "UploadCoverAsync 403 ACCOUNT_LOCKED → đăng xuất");

            var (s403, sess403, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Không đủ quyền." })));
            Check(!Await(s403.UploadCoverAsync("42", pngPath)).Success && sess403.IsSignedIn,
                "UploadCoverAsync 403 khác → Fail và giữ phiên");

            var (s404, _, _, _, _) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy đầu sách." })));
            Check(!Await(s404.UploadCoverAsync("999", pngPath)).Success, "UploadCoverAsync 404 → Fail");

            var (s500, _, _, _, _) = NewService(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
            Eq(ApiFailure.ServerMessage, Await(s500.UploadCoverAsync("42", pngPath)).Message, "UploadCoverAsync 500 → ServerMessage");

            var (sNet, _, _, _, _) = NewService(_ => throw new HttpRequestException("offline"));
            Eq(ApiFailure.NetworkMessage, Await(sNet.UploadCoverAsync("42", pngPath)).Message, "UploadCoverAsync mất mạng → NetworkMessage");
        }
        finally
        {
            foreach (var f in tempFiles)
                if (File.Exists(f)) File.Delete(f);
        }
    }

    private static (string? Name, string? FileName, string? MediaType, byte[] Bytes) AssertSinglePart(
        IReadOnlyList<(string? Name, string? FileName, string? MediaType, byte[] Bytes)> parts)
    {
        Eq(1, parts.Count, "multipart có đúng 1 phần tử");
        return parts[0];
    }

    private sealed class StubPickFiles : IFileDialogService
    {
        public string? NextImagePath { get; set; }
        public string? NextImageError { get; set; }
        public string? PickImage(out string? error)
        {
            error = NextImageError;
            return NextImageError is null ? NextImagePath : null;
        }
        public string? PickSaveCsv(string suggestedFileName) => null;
    }

    private static void AddEditBookCoverFlowWithApiBookService()
    {
        Group("BE-210 · AddEditBookViewModel chọn/xóa/tải ảnh bìa khi thêm và sửa sách qua ApiBookService");
        MockDataSeed.Reset();

        var tempFiles = new List<string>();
        string TempPng(string tag)
        {
            var path = Path.Combine(Path.GetTempPath(), $"libero-vm-{tag}-{Guid.NewGuid():N}.png");
            File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2]);
            tempFiles.Add(path);
            return path;
        }

        try
        {
            var img1 = TempPng("1");
            var img2 = TempPng("2");
            var failCoverUpload = false;

            var (svc, _, _, toasts, stub) = NewService(req =>
            {
                if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/categories")
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

                if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath == "/api/books")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.Created, SampleBookDetailDto(
                        id: 105, title: "Sách Có Bìa", category: "Công nghệ thông tin", totalCopies: 2, availableCopies: 2, coverUrl: null)));
                }

                if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/105")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 105, title: "Sách Có Bìa", category: "Công nghệ thông tin", totalCopies: 2, availableCopies: 2, coverUrl: null)));
                }

                if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/books/105")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 105, title: "Sách Có Bìa", category: "Công nghệ thông tin", totalCopies: 2, availableCopies: 2, coverUrl: null)));
                }

                if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath == "/api/books/105/cover")
                {
                    if (failCoverUpload)
                    {
                        return Task.FromResult(JsonResponse(HttpStatusCode.BadRequest, new ApiError
                        {
                            Status = 400,
                            Code = ApiErrorCodes.ValidationFailed,
                            Message = "Ảnh vượt quá 5 MB.",
                            FieldErrors = new Dictionary<string, string[]> { ["File"] = ["Ảnh vượt quá 5 MB."] }
                        }));
                    }

                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 105, title: "Sách Có Bìa", category: "Công nghệ thông tin", totalCopies: 2, availableCopies: 2,
                        coverUrl: "/covers/book-105.png")));
                }

                if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/88")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 88, title: "Sách Sẵn Ảnh", category: "Kinh tế", totalCopies: 2, availableCopies: 2,
                        coverUrl: "/covers/book-88-old.jpg")));
                }

                if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/books/88")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 88, title: "Sách Sẵn Ảnh", category: "Kinh tế", totalCopies: 2, availableCopies: 2,
                        coverUrl: "/covers/book-88-old.jpg")));
                }

                if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath == "/api/books/88/cover")
                {
                    return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleBookDetailDto(
                        id: 88, title: "Sách Sẵn Ảnh", category: "Kinh tế", totalCopies: 2, availableCopies: 2,
                        coverUrl: "/covers/book-88-new.png")));
                }

                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Not found" }));
            });

            // 1. Thêm mới: chọn ảnh lỗi → báo CoverError + toast; chọn ảnh hợp lệ, POST /books ok nhưng POST /cover lỗi 400
            //    → chuyển sang chế độ sửa (không tạo sách trùng lần 2), bấm Lưu lại chỉ gọi PUT + POST /cover rồi quay lại.
            var files = new StubPickFiles { NextImageError = "Ảnh vượt quá 5 MB." };
            var nav = new TrackingNav();
            var vm = new AddEditBookViewModel(svc, files, toasts, nav, editingBookId: null);
            V.WaitFor(() => !vm.IsLoading);

            vm.PickCoverCommand.Execute(null);
            Check(vm.HasCoverError && vm.CoverError == "Ảnh vượt quá 5 MB." && !vm.HasCover,
                "PickCover lỗi kích thước → đặt CoverError và không gắn CoverPath");

            files.NextImageError = null;
            files.NextImagePath = img1;
            vm.PickCoverCommand.Execute(null);
            Check(!vm.HasCoverError && vm.HasCover && vm.CanClearCover && vm.CoverPath == img1,
                "PickCover hợp lệ → hiện ảnh xem trước và cho phép Bỏ ảnh");

            vm.BookTitle = "Sách Có Bìa";
            vm.Author = "Tác giả";
            vm.Isbn = "978-604-9-10505-1";
            vm.SelectedCategory = "Công nghệ thông tin";
            vm.CopiesText = "2";
            vm.StartBarcode = "LB-003001";

            failCoverUpload = true;
            vm.SaveCommand.Execute(null);
            V.WaitFor(() => vm.HasCoverError && vm.IsEditMode);
            Eq(0, nav.BackCount, "tải ảnh bìa lỗi → ở lại form để sửa");
            Eq("0", vm.CopiesText, "sau khi tạo sách thành công đặt CopiesText=0 tránh thêm bản sao lặp");
            Eq(1, stub.Requests.Count(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/api/books"),
                "đã gọi POST /api/books một lần");
            Check(vm.CoverError == "Ảnh vượt quá 5 MB.", "hiển thị FieldErrors.File từ server ở CoverError");

            failCoverUpload = false;
            files.NextImagePath = img2;
            vm.PickCoverCommand.Execute(null);
            vm.SaveCommand.Execute(null);
            V.WaitFor(() => nav.BackCount == 1);
            Eq(1, stub.Requests.Count(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/api/books"),
                "bấm Lưu lại KHÔNG gọi POST /api/books lần thứ hai");
            Eq(1, stub.Requests.Count(r => r.Method == HttpMethod.Put && r.RequestUri!.AbsolutePath == "/api/books/105"),
                "gọi PUT /api/books/105");
            Eq(2, stub.Requests.Count(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/api/books/105/cover"),
                "tải lại ảnh bìa lên POST /api/books/105/cover và thành công");

            // 2. Chế độ sửa sách đã có ảnh bìa trên server: hiển thị ảnh, lưu không đổi ảnh không upload lại;
            //    chọn ảnh mới rồi Bỏ ảnh quay về ảnh server; chọn ảnh mới rồi Lưu gọi POST /cover.
            stub.Requests.Clear();
            var navEdit = new TrackingNav();
            var vmEdit = new AddEditBookViewModel(svc, files, toasts, navEdit, editingBookId: "88");
            V.WaitFor(() => !vmEdit.IsLoading);

            Eq("http://localhost:5080/covers/book-88-old.jpg", vmEdit.CoverPath,
                "AddEditBookViewModel hiển thị ảnh bìa sẵn có từ server");
            Check(vmEdit.HasCover && !vmEdit.CanClearCover,
                "ảnh đã lưu trên server không hiện nút Bỏ ảnh giả (chưa có DELETE cover)");

            vmEdit.SaveCommand.Execute(null);
            V.WaitFor(() => navEdit.BackCount == 1);
            Check(!stub.Requests.Any(r => r.RequestUri!.AbsolutePath.EndsWith("/cover", StringComparison.Ordinal)),
                "không chọn ảnh mới → không gọi POST /cover");

            var navEdit2 = new TrackingNav();
            var vmEdit2 = new AddEditBookViewModel(svc, files, toasts, navEdit2, editingBookId: "88");
            V.WaitFor(() => !vmEdit2.IsLoading);
            files.NextImagePath = img2;
            vmEdit2.PickCoverCommand.Execute(null);
            Check(vmEdit2.CanClearCover && vmEdit2.CoverPath == img2, "chọn ảnh mới trong chế độ sửa → bật nút Bỏ ảnh");
            vmEdit2.ClearCoverCommand.Execute(null);
            Eq("http://localhost:5080/covers/book-88-old.jpg", vmEdit2.CoverPath,
                "Bỏ ảnh khi đang sửa khôi phục về ảnh đã lưu trên server");
            Check(!vmEdit2.CanClearCover, "sau khi Bỏ ảnh không còn chờ tải ảnh mới");

            vmEdit2.PickCoverCommand.Execute(null);
            vmEdit2.SaveCommand.Execute(null);
            V.WaitFor(() => navEdit2.BackCount == 1);
            Eq(1, stub.Requests.Count(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/api/books/88/cover"),
                "chọn ảnh mới và Lưu → gọi POST /api/books/88/cover");

            // 3. Chế độ sửa kèm nhập thêm bản sao + đổi ảnh: PUT ok nhưng POST /cover lỗi → đặt lại CopiesText=0 & StartBarcode=""
            //    để bấm Lưu lại không gửi trùng mã vạch / cộng bản sao lần hai.
            stub.Requests.Clear();
            stub.RequestBodies.Clear();
            var navEditCopies = new TrackingNav();
            var vmEditCopies = new AddEditBookViewModel(svc, files, toasts, navEditCopies, editingBookId: "105");
            V.WaitFor(() => !vmEditCopies.IsLoading);

            vmEditCopies.CopiesText = "3";
            vmEditCopies.StartBarcode = "LB-009001";
            files.NextImagePath = img1;
            vmEditCopies.PickCoverCommand.Execute(null);
            failCoverUpload = true;
            vmEditCopies.SaveCommand.Execute(null);
            V.WaitFor(() => vmEditCopies.HasCoverError);
            Eq(0, navEditCopies.BackCount, "sửa sách kèm bản sao nhưng upload ảnh lỗi → ở lại form");
            Eq("0", vmEditCopies.CopiesText, "chế độ sửa đặt lại CopiesText=0 sau khi PUT đã lưu bản sao");
            Eq(string.Empty, vmEditCopies.StartBarcode, "chế độ sửa xóa StartBarcode sau khi PUT đã lưu bản sao");

            failCoverUpload = false;
            files.NextImagePath = img2;
            vmEditCopies.PickCoverCommand.Execute(null);
            vmEditCopies.SaveCommand.Execute(null);
            V.WaitFor(() => navEditCopies.BackCount == 1);

            var putBodies = stub.Requests
                .Select((r, idx) => (Req: r, Body: stub.RequestBodies[idx]))
                .Where(x => x.Req.Method == HttpMethod.Put && x.Req.RequestUri!.AbsolutePath == "/api/books/105")
                .Select(x => x.Body!)
                .ToList();
            Eq(2, putBodies.Count, "gọi PUT /api/books/105 hai lần");
            using (var secondPut = JsonDocument.Parse(putBodies[1]))
            {
                Eq(0, secondPut.RootElement.GetProperty("additionalCopies").GetInt32(),
                    "lần Lưu thứ hai gửi additionalCopies=0, không nhập trùng bản sao");
                Check(secondPut.RootElement.GetProperty("startBarcode").ValueKind == JsonValueKind.Null,
                    "lần Lưu thứ hai không gửi lại StartBarcode");
            }
        }
        finally
        {
            foreach (var f in tempFiles)
                if (File.Exists(f)) File.Delete(f);
        }
    }

    private sealed class RecordingDialogs : IDialogService
    {
        public DialogViewModelBase? ActiveDialog { get; private set; }
        public DialogViewModelBase? LastShown { get; private set; }
        public Task<bool> ShowAsync(DialogViewModelBase dialog)
        {
            LastShown = dialog;
            ActiveDialog = dialog;
            return Task.FromResult(true);
        }
        public Task<bool> ConfirmAsync(string title, string message, string confirmText = "Xác nhận", string cancelText = "Hủy", bool isDanger = false)
            => Task.FromResult(true);
        public Task ShowMessageAsync(string title, string message, string closeText = "Đóng") => Task.CompletedTask;
        public void CancelActive() { }
    }

    private static void CopyEndpointsAndDialogWithApiBookService()
    {
        Group("SYS-DF06 · ApiBookService & BookCopiesDialogViewModel quản lý bản sao lẻ qua API");
        MockDataSeed.Reset();

        var copy1 = new BookCopyDto
        {
            BookCopyId = 101,
            BookId = 42,
            Barcode = "LB-API-01",
            ConditionStatus = ContractCopyCondition.Good,
            Status = ContractCopyStatus.Available,
            ShelfLocation = "Tầng 1 · A1",
            Notes = null
        };
        var copy2 = new BookCopyDto
        {
            BookCopyId = 102,
            BookId = 42,
            Barcode = "LB-API-02",
            ConditionStatus = ContractCopyCondition.Good,
            Status = ContractCopyStatus.Borrowed,
            ShelfLocation = "Tầng 1 · A1",
            Notes = null
        };
        var copies = new List<BookCopyDto> { copy1, copy2 };

        var (apiBooks, _, _, toasts, stub) = NewService(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/inventory/stats")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new InventoryStatsDto
                {
                    TotalCopies = 2,
                    AvailableCopies = 1,
                    BorrowedOrReservedCopies = 1,
                    DamagedCopies = 0,
                    LostCopies = 0
                }));
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/42/copies")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, copies));
            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/books/copies/LB-API-01")
            {
                var body = JsonSerializer.Deserialize<UpdateBookCopyRequest>(stubLastBody(req), Web)!;
                var current = copies[0];
                var nextCond = body.ConditionStatus ?? current.ConditionStatus;
                var nextStatus = nextCond is ContractCopyCondition.Damaged or ContractCopyCondition.Lost
                    ? ContractCopyStatus.Withdrawn
                    : ContractCopyStatus.Available;
                copies[0] = new BookCopyDto
                {
                    BookCopyId = current.BookCopyId,
                    BookId = current.BookId,
                    Barcode = current.Barcode,
                    ConditionStatus = nextCond,
                    Status = nextStatus,
                    ShelfLocation = body.ShelfLocation ?? current.ShelfLocation,
                    Notes = body.Notes is null ? current.Notes : (string.IsNullOrWhiteSpace(body.Notes) ? null : body.Notes.Trim())
                };
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, copies[0]));
            }
            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/books/copies/LB-API-02")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.Conflict, new ApiError
                {
                    Status = 409,
                    Code = ApiErrorCodes.CopyNotAvailable,
                    Message = "Bản sao đang được mượn. Hãy xử lý khi độc giả trả sách."
                }));
            }
            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = [SampleBookDto(id: 42, title: "Sách API", totalCopies: 2, availableCopies: 1)],
                Page = 1, PageSize = 8, TotalCount = 1
            }));
        });

        static string stubLastBody(HttpRequestMessage req) => req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

        // 1. GetCopiesAsync gọi GET /api/books/42/copies và ánh xạ đủ ShelfLocation, Notes.
        var listRes = Await(apiBooks.GetCopiesAsync("42"));
        Check(listRes.Success && listRes.Value!.Count == 2, "GetCopiesAsync tải đủ 2 bản sao từ API");
        Eq("Tầng 1 · A1", listRes.Value![0].Location, "ánh xạ ShelfLocation → Location");
        Check(!Await(apiBooks.GetCopiesAsync("khong-phai-so")).Success, "mã sách không hợp lệ bị chặn ở adapter");

        // 2. Client chặn thiếu lý do khi báo hỏng/mất và thiếu vị trí khi sửa vị trí.
        var emptyReason = Await(apiBooks.SetCopyConditionAsync("LB-API-01", CopyCondition.Damaged, "  "));
        var emptyLoc = Await(apiBooks.UpdateCopyAsync("LB-API-01", " ", ""));
        Check(!emptyReason.Success && !emptyLoc.Success, "adapter chặn thiếu lý do và thiếu vị trí trước khi gửi HTTP");

        // 3. BookCopiesDialogViewModel + ManageBooksViewModel bật chỉnh sửa qua API thật.
        var apiBook = new Book { Id = "42", Title = "Sách API", Author = "TG", Isbn = "978-1", Category = "CNTT", TotalCopies = 2, AvailableCopies = 1 };
        var dialogs = new RecordingDialogs();
        var manageApi = new ManageBooksViewModel(apiBooks, new CsvBookExportService(), new V.FakeFiles(), toasts, new V.FakeNav(), dialogs);
        V.WaitFor(() => !manageApi.IsLoading);
        manageApi.ManageCopiesCommand.Execute(apiBook);
        V.WaitFor(() => dialogs.LastShown is BookCopiesDialogViewModel);
        var dlg = (BookCopiesDialogViewModel)dialogs.LastShown!;
        V.WaitFor(() => dlg.Rows.Count == 2);
        Check(dlg.CanEditCopies && !dlg.IsReadOnly && dlg.HasRows, "ManageBooksViewModel mở hộp thoại chỉnh sửa bản sao với ApiBookService");

        var row1 = dlg.Rows[0];
        row1.Location = "Tầng 3 · Z9";
        row1.Note = "Kệ mới";
        dlg.SaveLocationCommand.Execute(row1);
        V.WaitFor(() => copies[0].ShelfLocation == "Tầng 3 · Z9");
        Eq("Tầng 3 · Z9", row1.Location, "UpdateCopyAsync lưu vị trí qua PUT /api/books/copies/{barcode}");

        row1.Note = "Rách gáy";
        dlg.MarkDamagedCommand.Execute(row1);
        V.WaitFor(() => row1.Status == CopyStatus.Unavailable);
        Check(row1.Condition == CopyCondition.Damaged && row1.CanRestore && !row1.CanMarkProblem,
            "SetCopyConditionAsync báo hỏng chuyển sang Unavailable và bật nút Đưa lại kho");

        dlg.RestoreCommand.Execute(row1);
        V.WaitFor(() => row1.Status == CopyStatus.Available);
        Check(row1.Condition == CopyCondition.Good && row1.Note == string.Empty,
            "khôi phục về Tốt qua API đưa lại Available và xóa ghi chú hỏng");

        // 4. Bản đang mượn nhận 409 từ API (nếu ép gọi thẳng).
        var conflict = Await(apiBooks.SetCopyConditionAsync("LB-API-02", CopyCondition.Lost, "mất"));
        Check(!conflict.Success && conflict.ErrorCode == ApiErrorCodes.CopyNotAvailable,
            "409 COPY_NOT_AVAILABLE từ API được truyền đúng cho UI");

        // 5. Ghi đè canEditCopies: false vẫn khóa chỉnh sửa nếu caller yêu cầu rõ.
        var forcedReadOnly = new BookCopiesDialogViewModel(new MockBookService(), toasts, MockDataSeed.Books.First(b => b.Id == "B001"), canEditCopies: false);
        V.WaitFor(() => forcedReadOnly.Rows.Count > 0);
        Check(!forcedReadOnly.CanEditCopies && forcedReadOnly.IsReadOnly, "tham số canEditCopies: false vẫn hoạt động khi truyền tường minh");
    }

    private sealed class TrackingNav : INavigationService
    {
        public int BackCount { get; private set; }
        public AppRoute CurrentRoute => AppRoute.Dashboard;
        public object? CurrentParameter => null;
        public LIBERO.ViewModels.Pages.PageViewModelBase? CurrentPage => null;
        public bool CanGoBack => true;
        public Func<double>? ScrollOffsetProvider { get; set; }
        public event EventHandler<NavigatedEventArgs>? Navigated { add { } remove { } }
        public void Navigate(AppRoute route, object? parameter = null) { }
        public void NavigateRoot(AppRoute route, object? parameter = null) { }
        public void GoBack() => BackCount++;
    }
}
