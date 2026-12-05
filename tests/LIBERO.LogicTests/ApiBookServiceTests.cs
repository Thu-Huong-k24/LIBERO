using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookSummaryDto = LIBERO.Contracts.Books.BookSummaryDto;
using CategoryDto = LIBERO.Contracts.Books.CategoryDto;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;
using UiRole = LIBERO.Models.UserRole;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-201 (phần 1): kiểm thử adapter <see cref="ApiBookService"/> (tìm kiếm sách &amp; thể loại) trong LogicHarness:
/// ánh xạ DTO → model UI, đổi id int ↔ string, truy vấn/lọc/phân trang, từng loại lỗi (401, 403, 400, 409, 500, mất mạng),
/// cờ <c>Api:UseCatalog</c> và nối với <see cref="BrowseBooksViewModel"/>.
/// </summary>
public static class ApiBookServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        CategoriesMapping();
        SearchQueryAndDtoMapping();
        BookModelBackwardCompatibility();
        ErrorMappingAndFailures();
        CancellationAndUnimplementedMethods();
        CatalogFlagSelection();
        BrowseBooksViewModelWithApi();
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

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json")
    };

    private static (ApiBookService Service, DemoSessionContext Session, InMemoryTokenStore Tokens, FakeToasts Toasts, StubHandler Stub)
        NewService(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond, bool signedIn = true)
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
        return (new ApiBookService(client), session, tokens, toasts, stub);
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

    // ---------- Thể loại ----------

    private static void CategoriesMapping()
    {
        Group("FE-201 · ApiBookService.GetCategoriesAsync");

        var (svc, _, _, _, stub) = NewService(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories())));
        var result = Await(svc.GetCategoriesAsync());

        Check(result.Success, "tải danh sách thể loại thành công");
        Eq(2, result.Value!.Count, "đủ 2 thể loại");
        Eq("Công nghệ thông tin", result.Value[0], "giữ thứ tự và tiếng Việt có dấu");
        Eq("Kinh tế", result.Value[1], "thể loại thứ hai");
        Eq(HttpMethod.Get, stub.Requests[0].Method, "dùng GET");
        Eq("http://localhost:5080/api/categories", stub.Requests[0].RequestUri?.ToString(), "đúng route api/categories");
        Eq("jwt-reader", stub.Requests[0].Headers.Authorization?.Parameter, "gắn Bearer token");
    }

    // ---------- Tìm kiếm & ánh xạ DTO ----------

    private static void SearchQueryAndDtoMapping()
    {
        Group("FE-201 · ApiBookService.GetBooksAsync & ánh xạ BookSummaryDto → Book");

        // 1) Ánh xạ đầy đủ DTO + trường nullable + tin cậy AvailabilityStatus từ server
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

        // Gọi GetCategoriesAsync trước → bộ nhớ đệm có categoryId, không gọi lại api/categories khi lọc theo thể loại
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

        // 2) Chưa gọi GetCategoriesAsync mà lọc thẳng theo Category → tự tải api/categories một lần rồi search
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

        // 3) Thể loại không tồn tại trên server → trả danh sách rỗng mà không gửi search sai categoryId
        var unknownCatRes = Await(svcLazy.GetBooksAsync(new BookQuery(Category: "Không tồn tại", Page: 2, PageSize: 8)));
        Check(unknownCatRes.Success && unknownCatRes.Value!.Items.Count == 0 && unknownCatRes.Value.TotalCount == 0 && unknownCatRes.Value.Page == 2,
            "thể loại không tồn tại trả trang rỗng hợp lệ");
        Eq(3, stubLazy.Requests.Count, "thử làm mới categories một lần và không gọi /api/books/search với id bậy");

        // 4) Truy vấn mặc định không gửi tham số rỗng và kẹp page/pageSize tối thiểu 1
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

    private static void BookModelBackwardCompatibility()
    {
        Group("FE-201 · Model Book tương thích ngược giữa mock và API");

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
        var fields = new Dictionary<string, string[]> { ["PageSize"] = ["Số dòng mỗi trang không được vượt quá 100."] };
        var (s400, _, _, toast400, _) = NewService(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.BadRequest,
            new ApiError { Status = 400, Message = "Dữ liệu không hợp lệ.", Code = ApiErrorCodes.ValidationFailed, FieldErrors = fields })));
        var r400 = Await(s400.GetBooksAsync(new BookQuery(PageSize: 101)));
        Check(!r400.Success && r400.ErrorCode == ApiErrorCodes.ValidationFailed
            && r400.FieldErrors?["PageSize"][0] == "Số dòng mỗi trang không được vượt quá 100.",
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

    private static void CancellationAndUnimplementedMethods()
    {
        Group("FE-201 · Hủy chủ động và phương thức ngoài phạm vi phần 1");

        var (svc, _, _, toasts, _) = NewService(_ => throw new TaskCanceledException());
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var cancelled = false;
        try
        {
            Await(svc.GetBooksAsync(new BookQuery(), cts.Token));
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        Check(cancelled, "hủy chủ động ném OperationCanceledException");
        Eq(0, toasts.Shown.Count, "hủy chủ động không bắn toast lỗi");

        var detail = Await(svc.GetBookAsync("1"));
        Check(!detail.Success && !string.IsNullOrWhiteSpace(detail.Message), "GetBookAsync (BE-202) trả Fail rõ ràng thay vì ném ngoại lệ");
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

    private static void BrowseBooksViewModelWithApi()
    {
        Group("FE-201 · BrowseBooksViewModel chạy qua ApiBookService");

        var failSearch = false;
        var (svc, _, _, _, stub) = NewService(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/categories")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleCategories()));

            if (failSearch)
                return Task.FromResult(JsonResponse(HttpStatusCode.InternalServerError, new ApiError { Status = 500, Message = "boom" }));

            var items = req.RequestUri.Query.Contains("categoryId=7")
                ? new[] { SampleBookDto(id: 77, title: "Kinh tế học vi mô", category: "Kinh tế", totalCopies: 4, availableCopies: 1, status: BookAvailabilityStatus.Limited) }
                : new[] { SampleBookDto() };

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = items,
                Page = 1,
                PageSize = 4,
                TotalCount = items.Length
            }));
        });

        var vm = new BrowseBooksViewModel(svc, new V.FakeNav(), null);
        V.WaitFor(() => !vm.IsLoading);

        Check(!vm.HasError && vm.Categories.Count == 3 && vm.Books.Count == 1, "VM tải xong thể loại và trang 1 từ API");
        Eq("42", vm.Books[0].Id, "VM nhận Book id='42'");
        Eq(4, vm.Books[0].AvailableCopies, "VM nhận AvailableCopies=4");
        Eq("1 đầu sách", vm.ResultText, "VM hiển thị TotalCount");

        // Chọn thể loại "Kinh tế" → gửi categoryId=7
        vm.SelectedCategory = vm.Categories.First(c => c.Title == "Kinh tế");
        V.WaitFor(() => !vm.IsLoading && vm.Books.Count == 1 && vm.Books[0].Id == "77");
        Check(vm.Books[0].Title == "Kinh tế học vi mô" && vm.Books[0].StockStatus == StockStatus.Limited,
            "VM lọc theo thể loại gửi categoryId=7 và hiển thị kết quả mới");

        // Lỗi 500 → HasError + không coi là rỗng; Thử lại → phục hồi
        failSearch = true;
        vm.RetryCommand.Execute(null);
        V.WaitFor(() => !vm.IsLoading && vm.HasError);
        Check(vm.HasError && vm.ErrorMessage == ApiFailure.ServerMessage && !vm.IsEmpty,
            "API lỗi 500 → VM hiện trạng thái lỗi, không hiện EmptyState");

        failSearch = false;
        vm.RetryCommand.Execute(null);
        V.WaitFor(() => !vm.IsLoading && !vm.HasError && vm.Books.Count == 1);
        Check(!vm.HasError && vm.Books.Count == 1, "bấm Thử lại sau khi API phục hồi → tải lại thành công");
        Check(stub.Requests.Count >= 4, "đã gửi đúng các HTTP request qua ApiClient");
    }
}
