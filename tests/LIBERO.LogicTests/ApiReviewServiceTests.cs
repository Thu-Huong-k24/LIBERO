using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reviews;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using ContractPagedReviews = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Reviews.ReviewDto>;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-208: kiểm tra <see cref="ApiReviewService"/> (#30 GET /reviews, #31 POST /reviews),
/// <see cref="Book.CanReview"/> (#14), <see cref="MockReviewService"/> và <see cref="BookDetailViewModel"/>.
/// </summary>
public static class ApiReviewServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        GetReviewsMappingAndErrors();
        SubmitReviewMappingAndErrors();
        BookDetailViewModelReviewFlow();
        FlagSelection();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct));
            return await respond(request);
        }
    }

    private sealed class RecordingToasts(List<string> log) : IToastService
    {
        public ToastViewModel? CurrentToast => null;
        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null) => log.Add($"toast:{kind}:{title}:{message}");
        public void Dismiss() { }
    }

    private sealed class ReaderSession(string userId = "10", string displayName = "Độc giả Test", UserRole role = UserRole.Reader) : ISessionContext
    {
        public UserRole CurrentRole => role;
        public string UserId => userId;
        public string DisplayName => displayName;
        public string Initials => "DT";
        public string RoleDisplayName => role == UserRole.Reader ? "Độc giả" : "Thủ thư";
        public bool IsSignedIn => true;
        public event EventHandler? SessionChanged { add { } remove { } }
        public void SignIn(AuthenticatedUser user) { }
        public void SignOut() { }
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static (ApiReviewService Service, ApiBookService Books, StubHandler Stub, List<string> Log) NewServices(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
    {
        var log = new List<string>();
        var tokens = new InMemoryTokenStore();
        tokens.Set("tok");
        var session = new ReaderSession();
        var stub = new StubHandler(handler);
        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = Base.ToString() },
            tokens,
            new UiApiFailureHandler(session, new RecordingToasts(log), tokens),
            stub);
        return (new ApiReviewService(client), new ApiBookService(client), stub, log);
    }

    private static BookDetailDto SampleDetail(int bookId, decimal avg, bool? canReview) => new()
    {
        BookId = bookId,
        Title = "Lập trình C#",
        Isbn = "978-604-0001",
        AuthorId = 1,
        AuthorName = "Tác giả A",
        CategoryId = 2,
        CategoryName = "CNTT",
        TotalCopies = 4,
        AvailableCopies = 2,
        AvailabilityStatus = BookAvailabilityStatus.Limited,
        RatingAverage = avg,
        Price = 120_000m,
        IsActive = true,
        IsWishlisted = false,
        CanReview = canReview
    };

    private static void GetReviewsMappingAndErrors()
    {
        Group("BE-208 · ApiReviewService.GetReviewsAsync (#30)");

        var created = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.Zero);
        var (service, _, stub, _) = NewServices(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedReviews
        {
            Items =
            [
                new ReviewDto { ReviewId = 11, BookId = 77, ReaderName = "Nguyễn Văn A", Rating = 5, Comment = "Xuất sắc", CreatedAt = created }
            ],
            Page = 1,
            PageSize = 20,
            TotalCount = 1
        })));

        var ok = service.GetReviewsAsync("77", page: 1, pageSize: 20).GetAwaiter().GetResult();
        Check(ok.Success && ok.Value is not null, "GetReviewsAsync thành công");
        Eq("/api/books/77/reviews", stub.Requests[0].RequestUri!.AbsolutePath, "đúng route #30");
        Check(stub.Requests[0].RequestUri!.Query.Contains("page=1") && stub.Requests[0].RequestUri!.Query.Contains("pageSize=20"), "truyền query phân trang");
        Eq(1, ok.Value!.TotalCount, "giữ TotalCount");
        Eq("Nguyễn Văn A", ok.Value.Items[0].ReaderName, "ánh xạ ReaderName");
        Eq(5, ok.Value.Items[0].Rating, "ánh xạ Rating");
        Eq("Xuất sắc", ok.Value.Items[0].Comment, "ánh xạ Comment");

        var badId = service.GetReviewsAsync("B001").GetAwaiter().GetResult();
        Check(!badId.Success, "id không phải số nguyên → Fail");
        Eq(1, stub.Requests.Count, "không gọi HTTP khi bookId sai định dạng");

        var (errSvc, _, _, _) = NewServices(_ => Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy đầu sách." })));
        var notFound = errSvc.GetReviewsAsync("999").GetAwaiter().GetResult();
        Check(!notFound.Success && notFound.Message == "Không tìm thấy đầu sách.", "404 giữ thông báo server");
    }

    private static void SubmitReviewMappingAndErrors()
    {
        Group("BE-208 · ApiReviewService.SubmitReviewAsync (#31)");

        var (service, _, stub, _) = NewServices(_ => Task.FromResult(JsonResponse(HttpStatusCode.Created, new ReviewDto
        {
            ReviewId = 55,
            BookId = 77,
            ReaderName = "Độc giả Test",
            Rating = 4,
            Comment = "Hay",
            CreatedAt = DateTimeOffset.UtcNow
        })));

        // Validation client trước khi gọi HTTP
        Check(!service.SubmitReviewAsync("77", 0, "abc").GetAwaiter().GetResult().Success, "Rating = 0 bị chặn");
        Check(!service.SubmitReviewAsync("77", 6, "abc").GetAwaiter().GetResult().Success, "Rating = 6 bị chặn");
        Check(!service.SubmitReviewAsync("77", 5, "   ").GetAwaiter().GetResult().Success, "Comment rỗng bị chặn");
        Check(!service.SubmitReviewAsync("77", 5, new string('x', 1001)).GetAwaiter().GetResult().Success, "Comment > 1000 ký tự bị chặn");
        Eq(0, stub.Requests.Count, "validation lỗi không gửi HTTP");

        var ok = service.SubmitReviewAsync("77", 4, "  Hay  ").GetAwaiter().GetResult();
        Check(ok.Success && ok.Value is { Rating: 4, Comment: "Hay" }, "POST thành công ánh xạ ReviewDto");
        Eq("/api/books/77/reviews", stub.Requests[0].RequestUri!.AbsolutePath, "đúng route #31");
        Eq(HttpMethod.Post, stub.Requests[0].Method, "dùng POST");
        using (var doc = JsonDocument.Parse(stub.Bodies[0]))
        {
            Eq(4, doc.RootElement.GetProperty("rating").GetInt32(), "body rating");
            Eq("Hay", doc.RootElement.GetProperty("comment").GetString()!, "body comment đã trim");
        }

        var (conflictSvc, _, _, _) = NewServices(_ => Task.FromResult(JsonResponse(HttpStatusCode.Conflict, new ApiError
        {
            Status = 409,
            Code = ApiErrorCodes.ReviewNotAllowed,
            Message = "Bạn cần mượn và trả thành công cuốn sách này trước khi đánh giá."
        })));
        var conflict = conflictSvc.SubmitReviewAsync("77", 5, "Thử").GetAwaiter().GetResult();
        Check(!conflict.Success && conflict.ErrorCode == ApiErrorCodes.ReviewNotAllowed, "409 REVIEW_NOT_ALLOWED giữ nguyên Code");
    }

    private static void BookDetailViewModelReviewFlow()
    {
        Group("BE-208 · BookDetailViewModel hiển thị & gửi đánh giá (UC-09, BR-10, BR-24)");

        var reviewed = false;
        var (_, booksSvc, stub, _) = NewServices(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path == "/api/books/77" && req.Method == HttpMethod.Get)
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, SampleDetail(77, reviewed ? 4.50m : 4.00m, canReview: !reviewed)));
            if (path == "/api/books/77/reviews" && req.Method == HttpMethod.Get)
            {
                var list = new List<ReviewDto>();
                if (reviewed)
                    list.Add(new ReviewDto { ReviewId = 2, BookId = 77, ReaderName = "Độc giả Test", Rating = 5, Comment = "Rất hữu ích", CreatedAt = DateTimeOffset.UtcNow });
                list.Add(new ReviewDto { ReviewId = 1, BookId = 77, ReaderName = "Độc giả Trước", Rating = 4, Comment = "Ổn", CreatedAt = DateTimeOffset.UtcNow.AddDays(-1) });
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new ContractPagedReviews
                {
                    Items = list,
                    Page = 1,
                    PageSize = 20,
                    TotalCount = list.Count
                }));
            }
            if (path == "/api/books/77/reviews" && req.Method == HttpMethod.Post)
            {
                reviewed = true;
                return Task.FromResult(JsonResponse(HttpStatusCode.Created,
                    new ReviewDto { ReviewId = 2, BookId = 77, ReaderName = "Độc giả Test", Rating = 5, Comment = "Rất hữu ích", CreatedAt = DateTimeOffset.UtcNow }));
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = Base.ToString() },
            new InMemoryTokenStore(),
            null,
            stub);
        var reviewsSvc = new ApiReviewService(client);

        var toasts = new V.FakeToasts();
        var vm = new BookDetailViewModel(
            booksSvc,
            new MockReservationService(),
            new MockFavoriteService(),
            new ReaderSession("10", "Độc giả Test", UserRole.Reader),
            new V.FakeDialogs(),
            toasts,
            new V.FakeNav(),
            "77",
            reviews: reviewsSvc);

        V.WaitFor(() => !vm.IsLoading);
        Check(vm.CanWriteReview && !vm.ShowReviewEligibilityNotice, "Reader có CanReview=true → hiện form viết đánh giá");
        Eq(1, vm.Reviews.Count, "tải sẵn 1 đánh giá hiện có");
        Eq("Đánh giá từ độc giả (1)", vm.ReviewsHeaderText, "tiêu đề đếm số đánh giá");

        // Chọn sao và thử gửi khi nhận xét trống
        vm.SelectRatingCommand.Execute(3);
        Eq(3, vm.SelectedRating, "chọn sao = 3");
        Check(vm.RatingOptions[2].IsFilled && !vm.RatingOptions[3].IsFilled, "tô sáng đúng 3/5 sao");

        vm.SubmitReviewCommand.Execute(null);
        V.WaitFor(() => vm.HasReviewCommentError);
        Check(vm.HasReviewCommentError && !reviewed, "nhận xét trống báo lỗi cạnh ô nhập, không gửi HTTP");

        // Gửi hợp lệ
        vm.SelectRatingCommand.Execute(5);
        vm.ReviewComment = "Rất hữu ích";
        vm.SubmitReviewCommand.Execute(null);
        V.WaitFor(() => reviewed && !vm.IsLoading && vm.Reviews.Count == 2);

        Check(!vm.CanWriteReview && vm.ShowReviewEligibilityNotice, "sau khi đánh giá → khóa form viết lại");
        Eq(2, vm.Reviews.Count, "danh sách tự làm mới sau khi gửi");
        Eq("Độc giả Test", vm.Reviews[0].ReaderName, "đánh giá mới nhất lên đầu");
        Check(Math.Abs(vm.Book!.Rating - 4.5) < 0.001, "điểm trung bình cập nhật từ #14");

        // Librarian mở cùng sách -> không thấy form viết đánh giá
        var libVm = new BookDetailViewModel(
            booksSvc,
            new MockReservationService(),
            new MockFavoriteService(),
            new ReaderSession("2", "Thủ thư", UserRole.Librarian),
            new V.FakeDialogs(),
            toasts,
            new V.FakeNav(),
            "77",
            reviews: reviewsSvc);
        V.WaitFor(() => !libVm.IsLoading);
        Check(!libVm.IsReader && !libVm.CanWriteReview && !libVm.ShowReviewEligibilityNotice, "Thủ thư chỉ xem đánh giá, không hiện form viết");
        Check(libVm.Reviews.Count == 2, "Thủ thư vẫn xem được danh sách đánh giá");
    }

    private static void FlagSelection()
    {
        Group("BE-208 · MockReviewService & cờ Api:UseBooks / Api:UseCatalog");

        MockDataSeed.Reset();
        var mock = new MockReviewService();
        var (apiReviews, _, _, _) = NewServices(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

        var off = ServiceSelector.Pick<IReviewService>("Catalog/Books", useApi: false, () => mock, () => apiReviews);
        var on = ServiceSelector.Pick<IReviewService>("Catalog/Books", useApi: true, () => mock, () => apiReviews);
        Check(off is MockReviewService && on is ApiReviewService, "chọn đúng MockReviewService / ApiReviewService theo cờ");

        var b1 = mock.GetReviewsAsync("B001").GetAwaiter().GetResult();
        Check(b1.Success && b1.Value!.Items.Count >= 1, "mock có đánh giá mẫu cho B001");
    }
}
