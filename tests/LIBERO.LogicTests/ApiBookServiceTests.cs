using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookDetailDto = LIBERO.Contracts.Books.BookDetailDto;
using BookSummaryDto = LIBERO.Contracts.Books.BookSummaryDto;
using CategoryDto = LIBERO.Contracts.Books.CategoryDto;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;
using UiRole = LIBERO.Models.UserRole;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-201: kiểm thử adapter <see cref="ApiBookService"/> (tìm kiếm sách, thể loại và chi tiết sách) trong LogicHarness:
/// ánh xạ DTO → model UI, đổi id int ↔ string, truy vấn/lọc/phân trang, kẹp trang ngoài phạm vi, xuất CSV phân trang lớn,
/// TTL &amp; khử trùng danh mục, chi tiết sách (404 → null, id sai → Fail), fallback mock cho hàm chưa có endpoint,
/// từng loại lỗi (401, 403, 400, 409, 500, mất mạng), cờ <c>Api:UseCatalog</c> và nối với ViewModel.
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
        LargePageExportPagination();
        OutOfRangePageClamping();
        BookModelBackwardCompatibilityAndGuards();
        ErrorMappingAndFailures();
        CancellationAndFallbackDelegation();
        CatalogFlagSelection();
        ViewModelsWithApiBookService();
    }

    // ---------- Hỗ trợ ----------

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return respond(request);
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

        Check(cancelledSearch && cancelledDetail, "hủy chủ động GetBooksAsync và GetBookAsync đều ném OperationCanceledException");
        Eq(0, toasts.Shown.Count, "hủy chủ động không bắn toast lỗi");

        stub.Requests.Clear();
        Check(Await(svc.GetStockSummaryAsync()).Success, "GetStockSummaryAsync ủy quyền fallback thành công");
        Check(Await(svc.GetLowStockBooksAsync(3)).Success, "GetLowStockBooksAsync ủy quyền fallback thành công");
        Check(Await(svc.GetFeaturedBooksAsync(5)).Success, "GetFeaturedBooksAsync ủy quyền fallback thành công");
        Eq(0, stub.Requests.Count, "các hàm fallback không gửi HTTP request sai");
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
        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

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

        // Các màn hình dùng hàm chưa có endpoint vẫn tải bình thường khi bật cờ UseCatalog
        var manage = new ManageBooksViewModel(svc, new CsvBookExportService(), new V.FakeFiles(), new V.FakeToasts(), new V.FakeNav(), new V.FakeDialogs());
        V.WaitFor(() => !manage.IsLoading);
        Check(!manage.HasError && manage.Books.Count == 6 && manage.TitlesText != "0",
            "ManageBooksViewModel tải được danh sách API + thống kê fallback");

        var readerDash = new ReaderDashboardViewModel(svc, new MockLoanService(), new MockReservationService(), new V.FakeSession(), new V.FakeNav());
        V.WaitFor(() => !readerDash.IsLoading);
        Check(!readerDash.HasError && readerDash.FeaturedBooks.Count > 0, "ReaderDashboardViewModel không lỗi khi bật ApiBookService");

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
}
