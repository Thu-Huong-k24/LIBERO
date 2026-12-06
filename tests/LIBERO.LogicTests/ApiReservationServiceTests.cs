using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Data;
using static LIBERO.LogicTests.T;
using ContractStatus = LIBERO.Contracts.Reservations.ReservationStatus;
using UiStatus = LIBERO.Models.ReservationStatus;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-301: adapter <see cref="ApiReservationService"/> cho WPF (CONTRACT_MAPPING #21–#26).
/// Kiểm ánh xạ DTO → model UI, id int ↔ string, phân trang, lọc cục bộ, lỗi HTTP/mạng và cờ Api:UseReservations.
/// </summary>
public static class ApiReservationServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        MappingAndIds();
        InvalidIds();
        PagingAndFilter();
        ActiveReservation();
        ActiveReservationUsesServerFilter();
        PagingRobustness();
        ErrorResponses();
        FeatureFlagSelection();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string PathAndQuery, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body));
            return respond(request, Requests.Count);
        }
    }

    private sealed class RecordingFailureHandler : IApiFailureHandler
    {
        public List<ApiFailure> Failures { get; } = [];
        public void Handle(ApiFailure failure) => Failures.Add(failure);
    }

    private static (ApiReservationService Service, StubHandler Stub, RecordingFailureHandler Failures) Create(
        Func<HttpRequestMessage, int, HttpResponseMessage> respond)
    {
        var stub = new StubHandler(respond);
        var failures = new RecordingFailureHandler();
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, new InMemoryTokenStore(), failures, stub);
        return (new ApiReservationService(client), stub, failures);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static ReservationDto SampleDto(
        int id = 12,
        int bookId = 42,
        ContractStatus status = ContractStatus.Pending,
        string? copyBarcode = "LB-000123",
        DateTimeOffset? reservedAt = null)
    {
        var t = reservedAt ?? new DateTimeOffset(2026, 12, 5, 3, 0, 0, TimeSpan.Zero);
        return new ReservationDto
        {
            ReservationId = id,
            ReservationCode = $"RS-{id:D4}",
            BookId = bookId,
            BookTitle = $"Sách {bookId}",
            CoverImageUrl = "/covers/42.jpg",
            ReaderUserCode = "22520001",
            ReaderName = "Nguyễn Văn A",
            CopyBarcode = copyBarcode,
            ReservedAt = t,
            ExpirationDate = t.AddHours(72),
            Status = status,
            ProcessedAt = status == ContractStatus.Pending ? null : t.AddHours(1)
        };
    }

    private static void MappingAndIds()
    {
        Group("FE-301 · Ánh xạ ReservationDto → Reservation & chuyển id int ↔ string");

        var (svc, stub, _) = Create((_, _) => JsonResponse(HttpStatusCode.Created, SampleDto(id: 105, bookId: 77, copyBarcode: null)));
        var reserved = Await(svc.ReserveAsync("ignored-user-id", "77"));

        Check(reserved.Success, "ReserveAsync thành công");
        Eq("POST", stub.Requests[0].Method.Method, "Gửi POST");
        Eq("/api/reservations", stub.Requests[0].PathAndQuery, "Đúng route /api/reservations");
        Check(stub.Requests[0].Body.Contains("77"), "Body mang bookId = 77");
        Eq("105", reserved.Value!.Id, "Id giữ dạng số string cho nút hủy/xác nhận");
        Eq("77", reserved.Value.Book.Id, "Book.Id đổi sang string");
        Eq("22520001", reserved.Value.UserId, "UserId map từ ReaderUserCode");
        Eq("Nguyễn Văn A", reserved.Value.UserName, "UserName map từ ReaderName");
        Eq(string.Empty, reserved.Value.CopyBarcode, "CopyBarcode null → rỗng");
        Eq("/covers/42.jpg", reserved.Value.Book.CoverImagePath, "Giữ CoverImageUrl");
        Eq(DateTimeKind.Local, reserved.Value.RequestedAt.Kind, "RequestedAt đổi sang giờ địa phương (D-19)");

        // Kiểm đủ 6 trạng thái khi đọc về
        var statuses = new[]
        {
            (ContractStatus.Pending, UiStatus.Pending),
            (ContractStatus.Confirmed, UiStatus.Confirmed),
            (ContractStatus.Completed, UiStatus.Completed),
            (ContractStatus.Cancelled, UiStatus.Cancelled),
            (ContractStatus.Rejected, UiStatus.Rejected),
            (ContractStatus.Expired, UiStatus.Expired)
        };
        foreach (var (contractStatus, expectedUi) in statuses)
        {
            var (listSvc, _, _) = Create((_, _) => JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
            {
                Items = [SampleDto(status: contractStatus)],
                Page = 1,
                PageSize = 100,
                TotalCount = 1
            }));
            var res = Await(listSvc.GetReservationsAsync("u", new ReservationQuery()));
            Eq(expectedUi, res.Value![0].Status, $"Ánh xạ trạng thái {contractStatus}");
        }

        // Cancel / Confirm / Reject dùng đúng HTTP method và route
        var (actionSvc, actionStub, _) = Create((req, _) =>
        {
            var status = req.Method == HttpMethod.Delete ? ContractStatus.Cancelled
                : req.RequestUri!.AbsolutePath.EndsWith("/confirm") ? ContractStatus.Confirmed
                : ContractStatus.Rejected;
            return JsonResponse(HttpStatusCode.OK, SampleDto(id: 55, status: status));
        });

        Check(Await(actionSvc.CancelAsync("55")).Success, "CancelAsync thành công");
        Eq(("DELETE", "/api/reservations/55/cancel"), (actionStub.Requests[0].Method.Method, actionStub.Requests[0].PathAndQuery), "Cancel gọi DELETE /cancel");

        Check(Await(actionSvc.ConfirmAsync("55")).Success, "ConfirmAsync thành công");
        Eq(("PUT", "/api/reservations/55/confirm"), (actionStub.Requests[1].Method.Method, actionStub.Requests[1].PathAndQuery), "Confirm gọi PUT /confirm");

        Check(Await(actionSvc.RejectAsync("55")).Success, "RejectAsync thành công");
        Eq(("PUT", "/api/reservations/55/reject"), (actionStub.Requests[2].Method.Method, actionStub.Requests[2].PathAndQuery), "Reject gọi PUT /reject");
    }

    private static void InvalidIds()
    {
        Group("FE-301 · Từ chối id không hợp lệ trước khi gọi API");

        var (svc, stub, _) = Create((_, _) => throw new InvalidOperationException("Không được gọi HTTP khi id sai."));
        foreach (var bad in new[] { "", " ", "0", "-1", "RS-1001", "abc" })
        {
            Check(!Await(svc.ReserveAsync("u", bad)).Success, $"Reserve từ chối bookId='{bad}'");
            Check(!Await(svc.GetActiveReservationAsync("u", bad)).Success, $"GetActive từ chối bookId='{bad}'");
            Check(!Await(svc.CancelAsync(bad)).Success, $"Cancel từ chối id='{bad}'");
            Check(!Await(svc.ConfirmAsync(bad)).Success, $"Confirm từ chối id='{bad}'");
            Check(!Await(svc.RejectAsync(bad)).Success, $"Reject từ chối id='{bad}'");
        }
        Eq(0, stub.Requests.Count, "Không gửi HTTP request nào khi id sai");
    }

    private static void PagingAndFilter()
    {
        Group("FE-301 · Phân trang nhiều trang & lọc từ khóa");

        var t0 = new DateTimeOffset(2026, 12, 5, 1, 0, 0, TimeSpan.Zero);
        var (svc, stub, _) = Create((req, call) =>
        {
            var isPage1 = req.RequestUri!.Query.Contains("page=1");
            return JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
            {
                Items = isPage1
                    ? [SampleDto(id: 1, status: ContractStatus.Confirmed, reservedAt: t0.AddHours(3))]
                    : [SampleDto(id: 2, status: ContractStatus.Pending, reservedAt: t0.AddHours(1))],
                Page = isPage1 ? 1 : 2,
                PageSize = 100,
                TotalCount = 2
            });
        });

        var all = Await(svc.GetAllReservationsAsync(new ReservationQuery()));
        Check(all.Success, "GetAllReservationsAsync gom đủ 2 trang");
        Eq(2, stub.Requests.Count, "Gọi đúng 2 trang");
        Eq(2, all.Value!.Count, "Trả đủ 2 đơn");
        Eq("2", all.Value[0].Id, "Thủ thư: đơn Pending lên đầu dù tạo cũ hơn");

        // Lọc theo mã hiển thị RS-0002
        var filtered = Await(svc.GetAllReservationsAsync(new ReservationQuery("RS-0002")));
        Eq(1, filtered.Value!.Count, "Lọc theo ReservationCode khớp 1 đơn");
        Eq("2", filtered.Value[0].Id, "Đơn khớp là RS-0002");
    }

    private static void ActiveReservation()
    {
        Group("FE-301 · GetActiveReservationAsync phân biệt không có (Ok null) với lỗi tải (Fail)");

        var (hasActive, _, _) = Create((_, _) => JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
        {
            Items =
            [
                SampleDto(id: 1, bookId: 10, status: ContractStatus.Cancelled),
                SampleDto(id: 2, bookId: 10, status: ContractStatus.Confirmed)
            ],
            Page = 1,
            PageSize = 100,
            TotalCount = 2
        }));
        var found = Await(hasActive.GetActiveReservationAsync("u", "10"));
        Check(found.Success && found.Value is not null, "Tìm thấy đơn Confirmed đang hiệu lực");
        Eq("2", found.Value!.Id, "Chọn đúng đơn đang hiệu lực");

        var (onlyClosed, _, _) = Create((_, _) => JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
        {
            Items = [SampleDto(id: 1, bookId: 10, status: ContractStatus.Expired)],
            Page = 1,
            PageSize = 100,
            TotalCount = 1
        }));
        var missing = Await(onlyClosed.GetActiveReservationAsync("u", "10"));
        Check(missing.Success && missing.Value is null, "Không có đơn mở → Ok(null) (D-33)");

        var (broken, _, _) = Create((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var err = Await(broken.GetActiveReservationAsync("u", "10"));
        Check(!err.Success, "Lỗi 500 → Fail, không giả vờ Ok(null)");
    }

    private static void ActiveReservationUsesServerFilter()
    {
        Group("FE-301 · GetActiveReservationAsync lọc phía máy chủ theo trạng thái, dừng khi đã thấy đơn");

        var (svc, stub, _) = Create((req, _) =>
        {
            var pending = req.RequestUri!.Query.Contains("status=Pending");
            return JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
            {
                Items = pending ? [SampleDto(id: 5, bookId: 10, status: ContractStatus.Pending)] : [],
                Page = 1, PageSize = 100, TotalCount = pending ? 1 : 0
            });
        });
        var found = Await(svc.GetActiveReservationAsync("u", "10"));
        Check(found.Success && found.Value?.Id == "5", "Tìm thấy đơn Pending của đúng sách");
        Eq(1, stub.Requests.Count, "Thấy đơn ở lần lọc đầu thì không gọi thêm");
        Check(stub.Requests[0].PathAndQuery.Contains("status=Pending"), "Gửi bộ lọc status=Pending, không tải cả lịch sử");

        var (none, stubNone, _) = Create((_, _) => JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
        {
            Items = [], Page = 1, PageSize = 100, TotalCount = 0
        }));
        var missing = Await(none.GetActiveReservationAsync("u", "10"));
        Check(missing.Success && missing.Value is null, "Không có đơn mở → Ok(null)");
        Eq(2, stubNone.Requests.Count, "Hỏi cả Pending và Confirmed");
        Check(stubNone.Requests[1].PathAndQuery.Contains("status=Confirmed"), "Lần hai lọc status=Confirmed");
    }

    private static void PagingRobustness()
    {
        Group("FE-301 · Phân trang: loại dòng trùng và báo lỗi khi vượt giới hạn trang");

        // Giữa hai lần gọi có đơn mới: dòng của trang 1 trôi sang đầu trang 2 → không được hiện hai lần.
        var (dup, _, _) = Create((req, _) =>
        {
            var isPage1 = req.RequestUri!.Query.Contains("page=1");
            return JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
            {
                Items = isPage1 ? [SampleDto(id: 1)] : [SampleDto(id: 1), SampleDto(id: 2)],
                Page = isPage1 ? 1 : 2, PageSize = 100, TotalCount = 3
            });
        });
        var list = Await(dup.GetAllReservationsAsync(new ReservationQuery()));
        Check(list.Success, "Tải được dù có dòng trùng giữa các trang");
        Eq(2, list.Value!.Count, "Đơn trùng giữa hai trang chỉ xuất hiện một lần");

        // Máy chủ luôn báo còn dữ liệu: dừng ở giới hạn trang và báo lỗi, không trả danh sách cụt như đã đủ.
        var (endless, stubEndless, _) = Create((req, call) => JsonResponse(HttpStatusCode.OK, new LIBERO.Contracts.Common.PagedResult<ReservationDto>
        {
            Items = [SampleDto(id: call)], Page = call, PageSize = 100, TotalCount = 1_000_000
        }));
        var truncated = Await(endless.GetAllReservationsAsync(new ReservationQuery()));
        Check(!truncated.Success, "Vượt giới hạn trang → Fail, không im lặng cắt cụt");
        Eq(50, stubEndless.Requests.Count, "Dừng đúng ở giới hạn 50 trang");
    }

    private static void ErrorResponses()
    {
        Group("FE-301 · Ánh xạ đủ các mã lỗi HTTP và mất mạng");

        var codes = new[]
        {
            ApiErrorCodes.BookUnavailable,
            ApiErrorCodes.DuplicateReservation,
            ApiErrorCodes.ReaderHasUnpaidFines,
            ApiErrorCodes.ConcurrencyConflict,
            ApiErrorCodes.ReservationNotActionable
        };
        foreach (var code in codes)
        {
            var (svc, _, _) = Create((_, _) => JsonResponse(HttpStatusCode.Conflict, new ApiError
            {
                Status = 409,
                Code = code,
                Message = $"Lỗi {code}"
            }));
            var res = Await(svc.ReserveAsync("u", "10"));
            Check(!res.Success && res.ErrorCode == code && res.Message == $"Lỗi {code}", $"409 {code} giữ nguyên Code và Message");
        }

        // 400 giữ FieldErrors
        var (badReq, _, _) = Create((_, _) => JsonResponse(HttpStatusCode.BadRequest, new ApiError
        {
            Status = 400,
            Code = ApiErrorCodes.ValidationFailed,
            Message = "Dữ liệu không hợp lệ",
            FieldErrors = new Dictionary<string, string[]> { ["BookId"] = ["Phải dương"] }
        }));
        var res400 = Await(badReq.ReserveAsync("u", "10"));
        Check(!res400.Success && res400.FieldErrors is not null && res400.FieldErrors.ContainsKey("BookId"), "400 giữ FieldErrors.BookId");

        // 401
        var (unauth, _, failures401) = Create((_, _) => JsonResponse(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "Chưa đăng nhập" }));
        var res401 = Await(unauth.GetReservationsAsync("u", new ReservationQuery()));
        Check(!res401.Success && failures401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 báo ApiFailureKind.Unauthorized");

        // 403 thường và 403 ACCOUNT_LOCKED
        var (forbid, _, failures403) = Create((_, _) => JsonResponse(HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Không có quyền" }));
        var res403 = Await(forbid.ConfirmAsync("1"));
        Check(!res403.Success && failures403.Failures.Single().Kind == ApiFailureKind.Forbidden, "403 báo ApiFailureKind.Forbidden");

        var (locked, _, failuresLock) = Create((_, _) => JsonResponse(HttpStatusCode.Forbidden, new ApiError
        {
            Status = 403,
            Code = ApiErrorCodes.AccountLocked,
            Message = "Tài khoản bị khóa"
        }));
        var resLock = Await(locked.ReserveAsync("u", "10"));
        Check(!resLock.Success && resLock.ErrorCode == ApiErrorCodes.AccountLocked && failuresLock.Failures.Single().Kind == ApiFailureKind.AccountLocked,
            "403 ACCOUNT_LOCKED giữ ErrorCode và kích hoạt AccountLocked");

        // 500
        var (serverErr, _, _) = Create((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var res500 = Await(serverErr.RejectAsync("1"));
        Check(!res500.Success && res500.Message == ApiFailure.ServerMessage, "500 dùng thông báo máy chủ chung");

        // Mất mạng
        var (networkErr, _, _) = Create((_, _) => throw new HttpRequestException("Không kết nối được"));
        var resNet = Await(networkErr.CancelAsync("1"));
        Check(!resNet.Success && resNet.Message == ApiFailure.NetworkMessage, "Mất mạng báo NetworkMessage");
    }

    private static void FeatureFlagSelection()
    {
        Group("FE-301 · Cờ Api:UseReservations chọn đúng Mock/API");

        var api = ApiClientFactory.Create(new ApiOptions(), new InMemoryTokenStore());
        var mock = ServiceSelector.Pick<IReservationService>("Reservations", useApi: false, () => new MockReservationService(), () => new ApiReservationService(api));
        var real = ServiceSelector.Pick<IReservationService>("Reservations", useApi: true, () => new MockReservationService(), () => new ApiReservationService(api));

        Check(mock is MockReservationService, "Cờ tắt → MockReservationService");
        Check(real is ApiReservationService, "Cờ bật → ApiReservationService");
    }
}

