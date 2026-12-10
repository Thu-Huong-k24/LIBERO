using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Services.Api;
using LIBERO.Services.Data;
using LIBERO.ViewModels.Reader;
using static LIBERO.LogicTests.T;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-207 / FE Wishlist: kiểm adapter <see cref="ApiFavoriteService"/> (CONTRACT_MAPPING #14, #27–#29),
/// tích hợp <see cref="BookDetailViewModel"/> / <see cref="WishlistViewModel"/> và <see cref="ServiceSelector"/>.
/// </summary>
public static class ApiFavoriteServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        IsFavoriteMappingAndErrors();
        ToggleFavoriteTransitions();
        GetFavoriteIdsPagingAndErrors();
        ViewModelsAndFeatureFlag();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string PathAndQuery)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request.Method, request.RequestUri!.PathAndQuery));
            return await respond(request);
        }
    }

    private sealed class RecordingFailures : IApiFailureHandler
    {
        public List<ApiFailure> Failures { get; } = [];
        public void Handle(ApiFailure failure) => Failures.Add(failure);
    }

    private static (ApiFavoriteService Service, ApiBookService Books, StubHandler Stub, RecordingFailures Failures) Create(
        Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var stub = new StubHandler(req => Task.FromResult(handler(req)));
        var failures = new RecordingFailures();
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, new InMemoryTokenStore(), failures, stub);
        return (new ApiFavoriteService(client), new ApiBookService(client), stub, failures);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage ErrorResponse(HttpStatusCode status, string? code, string message)
        => JsonResponse(status, new ApiError { Status = (int)status, Code = code, Message = message });

    private static BookSummaryDto SampleSummary(int id, string title) => new()
    {
        BookId = id,
        Title = title,
        Isbn = $"978604000{id:D4}",
        AuthorName = "Tác giả",
        CategoryName = "CNTT",
        TotalCopies = 3,
        AvailableCopies = 2,
        AvailabilityStatus = BookAvailabilityStatus.Limited,
        RatingAverage = 4.5m
    };

    private static BookDetailDto SampleDetail(int id, bool? isWishlisted) => new()
    {
        BookId = id,
        Title = "Clean Code",
        Isbn = "9780132350884",
        AuthorId = 1,
        AuthorName = "Robert C. Martin",
        CategoryId = 2,
        CategoryName = "CNTT",
        Price = 120_000m,
        TotalCopies = 4,
        AvailableCopies = 4,
        AvailabilityStatus = BookAvailabilityStatus.Available,
        RatingAverage = 4.8m,
        IsActive = true,
        IsWishlisted = isWishlisted
    };

    private static void IsFavoriteMappingAndErrors()
    {
        Group("BE-207 · IsFavoriteAsync (#14)");

        var (svc, _, stub, _) = Create(req => req.RequestUri!.PathAndQuery switch
        {
            "/api/books/7" => JsonResponse(HttpStatusCode.OK, SampleDetail(7, true)),
            "/api/books/8" => JsonResponse(HttpStatusCode.OK, SampleDetail(8, false)),
            _ => ErrorResponse(HttpStatusCode.NotFound, null, "Không tìm thấy đầu sách.")
        });

        Check(!Await(svc.IsFavoriteAsync("u1", "abc")).Success, "id không phải số → Fail");
        Eq(0, stub.Requests.Count, "không gọi HTTP khi id sai");

        var t = Await(svc.IsFavoriteAsync("u1", "7"));
        Check(t.Success && t.Value, "IsWishlisted=true → Ok(true)");

        var f = Await(svc.IsFavoriteAsync("u1", "8"));
        Check(f.Success && !f.Value, "IsWishlisted=false → Ok(false)");

        var missing = Await(svc.IsFavoriteAsync("u1", "999"));
        Check(missing.Success && !missing.Value, "404 → Ok(false)");

        var (unauth, _, _, f401) = Create(_ => ErrorResponse(HttpStatusCode.Unauthorized, null, "401"));
        Check(!Await(unauth.IsFavoriteAsync("u1", "7")).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Fail");

        var (srvErr, _, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(!Await(srvErr.IsFavoriteAsync("u1", "7")).Success, "500 → Fail");

        var (netErr, _, _, _) = Create(_ => throw new HttpRequestException("down"));
        Eq(ApiFailure.NetworkMessage, Await(netErr.IsFavoriteAsync("u1", "7")).Message, "mất mạng → NetworkMessage");
    }

    private static void ToggleFavoriteTransitions()
    {
        Group("BE-207 · ToggleFavoriteAsync (#27, #28)");

        var wishlisted = false;
        var (svc, _, stub, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (req.Method == HttpMethod.Get && path == "/api/books/7")
                return JsonResponse(HttpStatusCode.OK, SampleDetail(7, wishlisted));
            if (req.Method == HttpMethod.Post && path == "/api/wishlist/7")
            {
                wishlisted = true;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            if (req.Method == HttpMethod.Delete && path == "/api/wishlist/7")
            {
                wishlisted = false;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        Check(Await(svc.ToggleFavoriteAsync("u1", "7")), "chưa thích → POST và trả true");
        Check(!Await(svc.ToggleFavoriteAsync("u1", "7")), "đã thích → DELETE và trả false");
        Eq(4, stub.Requests.Count, "2 cặp GET + POST / GET + DELETE");

        // Lỗi khi DELETE giữ nguyên trạng thái true
        var (delFail, _, _, failures) = Create(req =>
            req.Method == HttpMethod.Get
                ? JsonResponse(HttpStatusCode.OK, SampleDetail(7, true))
                : ErrorResponse(HttpStatusCode.InternalServerError, null, "Lỗi server"));
        Check(Await(delFail.ToggleFavoriteAsync("u1", "7")), "DELETE lỗi 500 → giữ true");
        Eq(ApiFailureKind.Server, failures.Failures.Single().Kind, "handler nhận 500");

        // Lỗi khi POST giữ nguyên trạng thái false
        var (postFail, _, _, _) = Create(req =>
            req.Method == HttpMethod.Get
                ? JsonResponse(HttpStatusCode.OK, SampleDetail(7, false))
                : ErrorResponse(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Khóa"));
        Check(!Await(postFail.ToggleFavoriteAsync("u1", "7")), "POST lỗi 403 → giữ false");

        // Review PR-27: GET lấy trạng thái hiện tại lỗi thì không được trả false cho sách đang được yêu thích
        // (nút sẽ chuyển sai sang "chưa thích" dù không có gì thay đổi). Dùng trạng thái đã biết gần nhất.
        var getFails = false;
        var (getFail, _, getStub, _) = Create(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/books/7")
                return getFails ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : JsonResponse(HttpStatusCode.OK, SampleDetail(7, true));
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/wishlist")
                return JsonResponse(HttpStatusCode.OK, new ContractPagedBooks { Items = [SampleSummary(9, "Refactoring")], Page = 1, PageSize = 100, TotalCount = 1 });
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        });
        Check(Await(getFail.IsFavoriteAsync("u1", "7")).Value, "nạp trạng thái: sách 7 đang được yêu thích");
        getFails = true;
        var before = getStub.Requests.Count;
        Check(Await(getFail.ToggleFavoriteAsync("u1", "7")), "Review PR-27: GET lỗi → giữ trạng thái đã biết (true), không trả false");
        Eq(before + 1, getStub.Requests.Count, "GET lỗi thì không gửi POST/DELETE");

        Await(getFail.GetFavoriteBookIdsAsync("u1"));
        Check(Await(getFail.ToggleFavoriteAsync("u1", "9")), "Review PR-27: sách có trong danh sách yêu thích đã tải, GET lỗi → giữ true");

        var (unknown, _, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(!Await(unknown.ToggleFavoriteAsync("u1", "7")), "chưa biết trạng thái và GET lỗi → false (không gọi thêm gì)");
    }

    private static void GetFavoriteIdsPagingAndErrors()
    {
        Group("BE-207 · GetFavoriteBookIdsAsync (#29)");

        var (svc, _, stub, _) = Create(req => req.RequestUri!.PathAndQuery switch
        {
            "/api/wishlist?page=1&pageSize=100" => JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = [SampleSummary(5, "A"), SampleSummary(6, "B")],
                Page = 1,
                PageSize = 100,
                TotalCount = 3
            }),
            "/api/wishlist?page=2&pageSize=100" => JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
            {
                Items = [SampleSummary(6, "B"), SampleSummary(9, "C")],
                Page = 2,
                PageSize = 100,
                TotalCount = 3
            }),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });

        var res = Await(svc.GetFavoriteBookIdsAsync("u1"));
        Check(res.Success, "tải đủ 2 trang wishlist");
        Eq(2, stub.Requests.Count, "gọi đúng 2 trang");
        Eq("5,6,9", string.Join(',', res.Value!), "gộp và khử trùng đúng thứ tự");

        var (netErr, _, _, _) = Create(_ => throw new HttpRequestException("down"));
        Eq(ApiFailure.NetworkMessage, Await(netErr.GetFavoriteBookIdsAsync("u1")).Message, "mất mạng → Fail");
    }

    private static void ViewModelsAndFeatureFlag()
    {
        Group("BE-207 · ViewModels (BookDetail, Wishlist) và cờ Api:UseCatalog");

        var wishlisted = new HashSet<int> { 7 };
        var (favSvc, bookSvc, _, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (req.Method == HttpMethod.Get && path == "/api/wishlist?page=1&pageSize=100")
                return JsonResponse(HttpStatusCode.OK, new ContractPagedBooks
                {
                    Items = wishlisted.Select(id => SampleSummary(id, $"Sách {id}")).ToList(),
                    Page = 1, PageSize = 100, TotalCount = wishlisted.Count
                });
            if (req.Method == HttpMethod.Get && path == "/api/books/7")
                return JsonResponse(HttpStatusCode.OK, SampleDetail(7, wishlisted.Contains(7)));
            if (req.Method == HttpMethod.Post && path == "/api/wishlist/7")
            {
                wishlisted.Add(7);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            if (req.Method == HttpMethod.Delete && path == "/api/wishlist/7")
            {
                wishlisted.Remove(7);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var wishlistVm = new WishlistViewModel(
            favSvc,
            bookSvc,
            new Phase7VmTests.FakeSession(),
            new Phase7VmTests.FakeToasts(),
            new Phase7VmTests.FakeNav());
        Phase7VmTests.WaitIdle(() => wishlistVm.IsLoading);
        Check(!wishlistVm.HasError && wishlistVm.Books.Count == 1 && wishlistVm.Books[0].Id == "7",
            "WishlistViewModel tải sách từ ApiFavoriteService + ApiBookService");

        wishlistVm.RemoveCommand.Execute(wishlistVm.Books[0]);
        Check(Phase7VmTests.WaitFor(() => wishlistVm.IsEmpty), "RemoveCommand bỏ khỏi danh sách qua DELETE /api/wishlist/7");
        Check(!wishlisted.Contains(7), "máy chủ giả đã xóa book 7 khỏi wishlist");

        var off = ApiOptions.Load(null);
        var on = ApiOptions.Load(null, n => n == "Api__UseCatalog" ? "true" : null);
        var pickedMock = ServiceSelector.Pick<IFavoriteService>("Catalog/Books", off.UseCatalog || off.UseBooks, () => new MockFavoriteService(), () => favSvc);
        var pickedApi = ServiceSelector.Pick<IFavoriteService>("Catalog/Books", on.UseCatalog || on.UseBooks, () => new MockFavoriteService(), () => favSvc);
        Check(pickedMock is MockFavoriteService, "cờ tắt → MockFavoriteService");
        Check(ReferenceEquals(favSvc, pickedApi), "UseCatalog bật → ApiFavoriteService");
    }
}
