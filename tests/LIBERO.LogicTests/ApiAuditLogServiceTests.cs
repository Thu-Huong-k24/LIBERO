using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Admin;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using ContractPagedAudit = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Admin.AuditLogDto>;
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-108 (nối UI): adapter <see cref="ApiAuditLogService"/> cho <c>GET /api/admin/audit-logs</c> (CONTRACT_MAPPING #45, UC-15, BR-36, D-16).
/// Kiểm: ánh xạ DTO → <see cref="AuditLogEntry"/> (hệ thống, nhóm, thành công/thất bại, chi tiết dễ đọc), không lọc → phân trang máy chủ,
/// có lọc → tải hết rồi lọc phía máy khách, lỗi 401/403/500/mất mạng, cờ <c>Api:UseConfig</c>, màn Cấu hình chạy với adapter.
/// Chỉ dùng máy chủ giả; không kiểm XAML.
/// </summary>
public static class ApiAuditLogServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 2, 0, 0, TimeSpan.Zero);

    public static void RunAll()
    {
        Mapping();
        DetailFormatting();
        ServerPagingWithoutFilters();
        ClientFilteringWithFilters();
        Failures();
        ViewModelAndFlag();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class RecordingToasts(List<string> log) : IToastService
    {
        public ToastViewModel? CurrentToast => null;
        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null) => log.Add($"toast:{kind}:{message}");
        public void Dismiss() { }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static (ApiAuditLogService Service, StubHandler Stub, List<string> Log) New(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var log = new List<string>();
        var tokens = new InMemoryTokenStore();
        var session = new DemoSessionContext();
        session.SignIn(new AuthenticatedUser("1", "Quản trị viên", "admin@libero.local", UiRole.Admin));
        session.SessionChanged += (_, _) => log.Add(session.IsSignedIn ? "signed-in" : "signed-out");
        var stub = new StubHandler(respond);
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, tokens, new UiApiFailureHandler(session, new RecordingToasts(log), tokens), stub);
        return (new ApiAuditLogService(client), stub, log);
    }

    private static AuditLogDto Dto(long id, string action, string? type, string? targetId, string? detail = null, string? userCode = "AD0001",
        string? userName = "Quản Trị Viên", int minutes = 0) => new()
    {
        AuditId = id, Action = action, TargetType = type, TargetId = targetId, Detail = detail, UserCode = userCode, UserName = userName,
        CreatedAt = T0.AddMinutes(minutes)
    };

    private static ContractPagedAudit Page(IReadOnlyList<AuditLogDto> items, int page, int pageSize, int total)
        => new() { Items = items, Page = page, PageSize = pageSize, TotalCount = total };

    // ---------- Ánh xạ ----------

    private static void Mapping()
    {
        Group("BE-108 · AuditLogDto → AuditLogEntry (người thực hiện, nhóm, kết quả)");

        var entry = ApiAuditLogService.Map(Dto(42, "Đổi cấu hình", "SystemConfig", "Business", "{\"before\":{\"maxBooks\":5},\"after\":{\"maxBooks\":7}}"));
        Eq("42", entry.Id, "Id = AuditId dạng chuỗi");
        Eq(T0.LocalDateTime, entry.Time, "Time = CreatedAt (UTC) đổi sang giờ máy (D-19)");
        Eq("AD0001", entry.ActorId, "ActorId = UserCode");
        Eq("Quản Trị Viên", entry.ActorName, "ActorName = UserName");
        Eq(AuditCategory.Config, entry.Category, "SystemConfig → nhóm Cấu hình");
        Eq("SystemConfig Business", entry.Target, "Target = TargetType + TargetId");
        Check(entry.Success, "hành động bình thường → thành công");

        var system = ApiAuditLogService.Map(Dto(1, "Tạo tài khoản", "User", "AD0001", null, userCode: null, userName: null));
        Eq(ApiAuditLogService.SystemActorName, system.ActorName, "không có người thực hiện → 'Hệ thống' (job nền, bootstrap)");
        Eq(string.Empty, system.Detail, "Detail null → chuỗi rỗng");

        Eq(AuditCategory.Account, ApiAuditLogService.CategoryOf("User", "Khóa tài khoản"), "User → Tài khoản");
        Eq(AuditCategory.Security, ApiAuditLogService.CategoryOf("User", "Đổi mật khẩu thất bại"), "đổi mật khẩu → Bảo mật (dù đối tượng là User)");
        Eq(AuditCategory.Borrowing, ApiAuditLogService.CategoryOf("Fine", "Thu tiền phạt"), "Fine → Mượn trả");
        Eq(AuditCategory.Borrowing, ApiAuditLogService.CategoryOf("Loan", "Lập phiếu mượn"), "Loan → Mượn trả");
        Eq(AuditCategory.Reservation, ApiAuditLogService.CategoryOf("Reservation", "Xác nhận đặt giữ"), "Reservation → Đặt giữ");
        Eq(AuditCategory.Inventory, ApiAuditLogService.CategoryOf("Book", "Thêm sách mới"), "Book → Kho sách");

        Check(ApiAuditLogService.IsFailure("Đổi mật khẩu thất bại", null), "tên hành động chứa 'thất bại' → thất bại");
        Check(ApiAuditLogService.IsFailure("Gửi email thử", "{\"result\":\"Thất bại\",\"note\":\"Máy chủ SMTP từ chối\"}"), "gửi thử result=Thất bại → thất bại");
        Check(!ApiAuditLogService.IsFailure("Gửi email thử", "{\"result\":\"Thành công\"}"), "gửi thử thành công → thành công");
        Check(!ApiAuditLogService.IsFailure("Đổi cấu hình", "không phải JSON"), "chi tiết không phải JSON → không ném, coi là thành công");
    }

    private static void DetailFormatting()
    {
        Group("BE-108 · Chi tiết JSON { before, after, note } → câu dễ đọc");

        Eq("maxBooks: 5 → 7; Tham số nghiệp vụ", ApiAuditLogService.FormatDetail(
            "{\"before\":{\"maxBooks\":5,\"loanDays\":14},\"after\":{\"maxBooks\":7,\"loanDays\":14},\"note\":\"Tham số nghiệp vụ\"}"),
            "chỉ liệt kê trường đổi giá trị, rồi ghi chú");
        Eq("role: Reader → Librarian", ApiAuditLogService.FormatDetail("{\"before\":{\"role\":\"Reader\"},\"after\":{\"role\":\"Librarian\"}}"), "chuỗi hiển thị không ngoặc kép");
        Eq("status: Active; Admin tạo tài khoản.", ApiAuditLogService.FormatDetail("{\"after\":{\"status\":\"Active\"},\"note\":\"Admin tạo tài khoản.\"}"), "chỉ có after");
        Eq("result: Thất bại; Máy chủ SMTP từ chối", ApiAuditLogService.FormatDetail("{\"result\":\"Thất bại\",\"note\":\"Máy chủ SMTP từ chối\"}"), "trường khác giữ nguyên tên");
        Eq("loanCode: TX-0001", ApiAuditLogService.FormatDetail("{\"loanCode\":\"TX-0001\",\"note\":null}"), "note null bị bỏ qua");
        Eq("không phải JSON", ApiAuditLogService.FormatDetail("không phải JSON"), "không đọc được JSON → trả nguyên văn");
        Eq(string.Empty, ApiAuditLogService.FormatDetail(null), "null → rỗng");
    }

    // ---------- Không lọc / có lọc ----------

    private static void ServerPagingWithoutFilters()
    {
        Group("BE-108 · Không bộ lọc: phân trang trên máy chủ (D-16)");

        var (svc, stub, _) = New(_ => Json(HttpStatusCode.OK, Page([Dto(9, "Đổi cấu hình", "SystemConfig", "Business"), Dto(8, "Thêm sách mới", "Book", "12")], 2, 2, 7)));
        var result = Await(svc.GetEntriesAsync(new AuditQuery(Page: 2, PageSize: 2)));

        Check(result.Success, "200 → thành công");
        Eq("/api/admin/audit-logs?page=2&pageSize=2", stub.Paths.Single(), "gửi đúng page/pageSize, một request");
        Eq(7, result.Value!.TotalCount, "TotalCount của máy chủ");
        Eq(2, result.Value.Items.Count, "giữ nguyên số dòng trang hiện tại");
        Eq("9", result.Value.Items[0].Id, "giữ thứ tự mới nhất trước của máy chủ");

        var (big, bigStub, _) = New(_ => Json(HttpStatusCode.OK, Page([], 1, 100, 0)));
        Await(big.GetEntriesAsync(new AuditQuery(Page: 1, PageSize: 500)));
        Eq("/api/admin/audit-logs?page=1&pageSize=100", bigStub.Paths.Single(), "pageSize chặn về 100 (BR-45)");

        var calls = 0;
        var (beyond, beyondStub, _) = New(req =>
        {
            calls++;
            return req.RequestUri!.Query.Contains("page=5")
                ? Json(HttpStatusCode.OK, Page([], 5, 10, 12))
                : Json(HttpStatusCode.OK, Page([Dto(1, "Thêm sách mới", "Book", "1")], 2, 10, 12));
        });
        var pulled = Await(beyond.GetEntriesAsync(new AuditQuery(Page: 5, PageSize: 10)));
        Check(pulled.Success && pulled.Value!.Page == 2 && pulled.Value.Items.Count == 1, "trang vượt quá tổng → kéo về trang cuối (như mock)");
        Eq(2, calls, "gọi lại đúng một lần cho trang cuối");
    }

    private static void ClientFilteringWithFilters()
    {
        Group("BE-108 · Có bộ lọc: tải hết các trang rồi lọc phía máy khách (máy chủ không lọc, D-16)");

        var all = new List<AuditLogDto>
        {
            Dto(5, "Đổi mật khẩu thất bại", "User", "22520001", null, "22520001", "Nguyễn Văn An", 50),
            Dto(4, "Đổi cấu hình", "SystemConfig", "Business", "{\"note\":\"Tham số nghiệp vụ\"}", minutes: 40),
            Dto(3, "Gửi email thử", "SystemConfig", "Smtp", "{\"result\":\"Thất bại\"}", minutes: 30),
            Dto(2, "Thêm sách mới", "Book", "12", null, "NV0001", "Thủ Thư", 20),
            Dto(1, "Tạo tài khoản", "User", "AD0001", null, null, null, 10)
        };
        var (svc, stub, _) = New(req =>
        {
            var q = req.RequestUri!.Query;
            return q.Contains("page=1&") ? Json(HttpStatusCode.OK, Page(all.Take(3).ToList(), 1, 100, 5))
                : Json(HttpStatusCode.OK, Page(all.Skip(3).ToList(), 2, 100, 5));
        });

        var config = Await(svc.GetEntriesAsync(new AuditQuery(Category: AuditCategory.Config, Page: 1, PageSize: 10)));
        Check(config.Success && config.Value!.TotalCount == 2 && config.Value.Items.All(e => e.Category == AuditCategory.Config), "lọc nhóm Cấu hình → 2 dòng");
        Check(stub.Paths.All(p => p.Contains("pageSize=100")), "tải theo trang 100 dòng");
        Eq(2, stub.Paths.Count, "tải đủ 2 trang (5 dòng)");

        var failed = Await(svc.GetEntriesAsync(new AuditQuery(SuccessOnly: false)));
        Check(failed.Value!.Items.Select(e => e.Id).SequenceEqual(["5", "3"]), "lọc 'Thất bại' → đổi mật khẩu thất bại và gửi thử thất bại, mới nhất trước");

        var keyword = Await(svc.GetEntriesAsync(new AuditQuery(Keyword: "thủ thư")));
        Check(keyword.Value!.Items.Select(e => e.Id).SequenceEqual(["2"]), "từ khóa khớp họ tên người thực hiện (không dấu, không phân biệt hoa thường)");

        var paged = Await(svc.GetEntriesAsync(new AuditQuery(SuccessOnly: true, Page: 2, PageSize: 2)));
        Check(paged.Value!.TotalCount == 3 && paged.Value.Page == 2 && paged.Value.Items.Count == 1, "phân trang sau khi lọc (3 dòng thành công, trang 2 cỡ 2 → 1 dòng)");
    }

    private static void Failures()
    {
        Group("BE-108 · Lỗi GET /api/admin/audit-logs → kết quả cho UI");

        var (s401, _, l401) = New(_ => Json(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "Hết phiên." }));
        Check(!Await(s401.GetEntriesAsync(new AuditQuery())).Success && l401.Contains("signed-out"), "401 → thất bại và đăng xuất");

        var (s403, _, l403) = New(_ => Json(HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Bạn không có quyền thực hiện thao tác này." }));
        Check(!Await(s403.GetEntriesAsync(new AuditQuery())).Success && !l403.Contains("signed-out"), "403 sai vai trò → thất bại, không đăng xuất");

        var (lockSvc, _, lockLog) = New(_ => Json(HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Tài khoản của bạn đã bị khóa.", Code = ApiErrorCodes.AccountLocked }));
        var locked = Await(lockSvc.GetEntriesAsync(new AuditQuery()));
        Check(!locked.Success && locked.ErrorCode == ApiErrorCodes.AccountLocked && lockLog.Contains("signed-out"), "403 ACCOUNT_LOCKED → báo rồi đăng xuất");

        var (s500, _, _) = New(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("<html>lỗi</html>") });
        Eq(ApiFailure.ServerMessage, Await(s500.GetEntriesAsync(new AuditQuery(Keyword: "x"))).Message, "500 (cả nhánh có lọc) → thông báo chung");

        var (net, _, _) = New(_ => throw new HttpRequestException("mất mạng"));
        Eq(ApiFailure.NetworkMessage, Await(net.GetEntriesAsync(new AuditQuery())).Message, "mất mạng → thông báo kết nối");

        var (bad, _, _) = New(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"items\":null,\"page\":1,\"pageSize\":10,\"totalCount\":0}", Encoding.UTF8, "application/json") });
        Eq(ApiAuditLogService.InvalidResponseMessage, Await(bad.GetEntriesAsync(new AuditQuery())).Message, "phản hồi thiếu Items → lỗi rõ ràng");
    }

    private static void ViewModelAndFlag()
    {
        Group("BE-108 · Tab Audit log của SystemConfigViewModel chạy với ApiAuditLogService; cờ Api:UseConfig");

        var (svc, _, _) = New(_ => Json(HttpStatusCode.OK, Page([Dto(2, "Đổi cấu hình", "SystemConfig", "Business", "{\"before\":{\"maxBooks\":5},\"after\":{\"maxBooks\":7}}")], 1, 10, 1)));
        var vm = new SystemConfigViewModel(new MockSystemSettingsService(), svc, new Phase7VmTests.FakeDialogs(), new Phase7VmTests.FakeToasts(), 2);
        Phase7VmTests.WaitIdle(() => vm.IsLoading);

        Check(!vm.HasError && vm.AuditRows.Count == 1, "tab Audit nạp dòng từ API");
        Eq("maxBooks: 5 → 7", vm.AuditRows[0].Detail, "chi tiết hiển thị dạng dễ đọc");
        Check(!vm.AuditNotice.Contains("dữ liệu mẫu"), "ghi chú không còn nói 'dữ liệu mẫu' khi dùng API", vm.AuditNotice);

        var mockVm = new SystemConfigViewModel(new MockSystemSettingsService(), new MockAuditLogService(), new Phase7VmTests.FakeDialogs(), new Phase7VmTests.FakeToasts(), 2);
        Check(mockVm.AuditNotice.Contains("dữ liệu mẫu"), "mock: vẫn ghi rõ là dữ liệu mẫu");

        var off = ServiceSelector.Pick<IAuditLogService>("Config", useApi: false, () => new MockAuditLogService(), () => svc);
        var on = ServiceSelector.Pick<IAuditLogService>("Config", useApi: true, () => new MockAuditLogService(), () => svc);
        Check(off is MockAuditLogService && on is ApiAuditLogService, "cờ tắt → mock, cờ bật → ApiAuditLogService");
    }
}
