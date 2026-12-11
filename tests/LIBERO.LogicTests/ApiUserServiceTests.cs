using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Dialogs;
using LIBERO.ViewModels.Shell;
using LIBERO.ViewModels.Reader;
using static LIBERO.LogicTests.T;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using ContractStatus = LIBERO.Contracts.Users.UserStatus;
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-101 (phần 2): adapter <see cref="ApiUserService"/> cho hồ sơ và đổi mật khẩu của chính mình (CONTRACT_MAPPING #6–#8, UC-18).
/// Kiểm: ánh xạ <c>UserDto</c> → <c>LibraryUser</c> (id <c>int</c> ↔ <c>string</c>, trạng thái, UTC → giờ máy), request gửi đi, từng loại lỗi
/// (400 có <c>FieldErrors</c>, 401, 403, 409 theo <c>Code</c>, 500, mất mạng), rào "chỉ hồ sơ của chính mình", phần quản trị chưa nối,
/// màn Tài khoản của độc giả dùng adapter không đổi ViewModel, cờ <c>Api:UseUsers</c> bật/tắt. Chỉ dùng máy chủ giả; không kiểm XAML.
/// </summary>
public static class ApiUserServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        Mapping();
        GetProfileRequest();
        UpdateProfile();
        ChangePassword();
        SelfOnlyGuard();
        Failures();
        AdminList();
        AdminSummary();
        AdminCreate();
        AdminFailures();
        AdminUpdateLock();
        UserEditorDialogIntegration();
        AccountViewModelIntegration();
        DisplayCodes();
        FlagSelection();
    }

    // ---------- Hỗ trợ ----------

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

        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null)
            => log.Add($"toast:{kind}:{title}:{message}");

        public void Dismiss()
        {
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static StubHandler Respond(HttpStatusCode status, object body) => new(_ => Task.FromResult(Json(status, body)));

    private static ApiError Error(int status, string message, string? code = null, Dictionary<string, string[]>? fields = null)
        => new() { Status = status, Message = message, Code = code, FieldErrors = fields };

    private static UserDto Dto(
        int id = 7, string fullName = "Lê Minh Anh", string email = "anh@uit.edu.vn", string? phone = "0912345678",
        ContractRole role = ContractRole.Reader, ContractStatus status = ContractStatus.Active)
        => new()
        {
            UserId = id,
            UserCode = "22520001",
            FullName = fullName,
            Email = email,
            Phone = phone,
            IdentityNumber = "079200000001",
            Role = role,
            Status = status,
            CreatedAt = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero)
        };

    private static (ApiUserService Service, DemoSessionContext Session, List<string> Log) New(StubHandler stub, string? signedInAs = "7")
    {
        var log = new List<string>();
        var tokens = new InMemoryTokenStore();
        var session = new DemoSessionContext();
        if (signedInAs is not null)
            session.SignIn(new AuthenticatedUser(signedInAs, "Lê Minh Anh", "anh@uit.edu.vn", UiRole.Reader));
        session.SessionChanged += (_, _) => log.Add(session.IsSignedIn ? "signed-in" : "signed-out");

        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = Base.ToString() }, tokens, new UiApiFailureHandler(session, new RecordingToasts(log), tokens), stub);
        return (new ApiUserService(client, session), session, log);
    }

    // ---------- Ánh xạ ----------

    private static void Mapping()
    {
        Group("FE-101 · GetUserAsync: UserDto → LibraryUser");

        var (service, _, _) = New(Respond(HttpStatusCode.OK, Dto()));
        var result = Await(service.GetUserAsync("7"));

        Check(result.Success && result.Value is not null, "hồ sơ của chính mình: thành công có giá trị");
        var user = result.Value!;
        Eq("7", user.Id, "id int 7 → string \"7\"");
        Eq("22520001", user.UserCode, "FE-105 · BR-26: UserCode → mã người dùng / mã thẻ");
        Eq("079200000001", user.IdentityNumber, "FE-105: IdentityNumber → số CCCD/thẻ SV");
        Eq("22520001", user.DisplayCode, "FE-105 · BR-26: mã hiển thị là mã thẻ, không phải id nội bộ \"7\"");
        Eq("Lê Minh Anh", user.FullName, "họ tên");
        Eq("anh@uit.edu.vn", user.Email, "email");
        Eq("0912345678", user.Phone, "số điện thoại");
        Eq(UiRole.Reader, user.Role, "vai trò Reader");
        Check(user.IsActive && user.Status == AccountStatus.Active, "Status Active → IsActive");
        Eq(DateTimeKind.Local, user.CreatedAt.Kind, "CreatedAt đổi sang giờ địa phương (D-19)");
        Eq(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero).LocalDateTime, user.CreatedAt, "CreatedAt đúng thời điểm UTC đã đổi");

        foreach (var (contract, ui) in new[] { (ContractRole.Librarian, UiRole.Librarian), (ContractRole.Admin, UiRole.Admin) })
        {
            var (s, _, _) = New(Respond(HttpStatusCode.OK, Dto(role: contract)));
            Eq(ui, Await(s.GetUserAsync("7")).Value?.Role, $"vai trò {contract} → {ui}");
        }

        var (locked, _, _) = New(Respond(HttpStatusCode.OK, Dto(status: ContractStatus.Locked)));
        var lockedUser = Await(locked.GetUserAsync("7")).Value!;
        Check(!lockedUser.IsActive && lockedUser.Status == AccountStatus.Locked, "Status Locked → IsActive = false");

        var (noPhone, _, _) = New(Respond(HttpStatusCode.OK, Dto(phone: null)));
        Eq(string.Empty, Await(noPhone.GetUserAsync("7")).Value?.Phone, "Phone null → chuỗi rỗng");

        var (big, _, _) = New(Respond(HttpStatusCode.OK, Dto(id: int.MaxValue)), signedInAs: "2147483647");
        Eq("2147483647", Await(big.GetUserAsync("2147483647")).Value?.Id, "id lớn nhất của int vẫn đúng");

        var (other, _, _) = New(Respond(HttpStatusCode.OK, Dto(id: 8)));
        var mismatch = Await(other.GetUserAsync("7"));
        Check(!mismatch.Success && mismatch.Message == ApiUserService.InvalidResponseMessage,
            "máy chủ trả hồ sơ của người khác: thất bại, không hiện nhầm hồ sơ");
    }

    private static void GetProfileRequest()
    {
        Group("FE-101 · GetUserAsync: request");

        var stub = Respond(HttpStatusCode.OK, Dto());
        var (service, _, _) = New(stub);
        Await(service.GetUserAsync("7"));

        Eq(1, stub.Requests.Count, "một request");
        Eq(HttpMethod.Get, stub.Requests[0].Method, "dùng GET");
        Eq("/api/me", stub.Requests[0].RequestUri?.AbsolutePath, "đúng route CONTRACT_MAPPING #6");
    }

    // ---------- Cập nhật hồ sơ ----------

    private static void UpdateProfile()
    {
        Group("FE-101 · UpdateProfileAsync");

        var stub = Respond(HttpStatusCode.OK, Dto(fullName: "Tên Mới", phone: "0987654321"));
        var (service, _, _) = New(stub);
        var result = Await(service.UpdateProfileAsync("7", "  Tên Mới  ", "0987 654 321"));

        Check(result.Success && result.Value is not null, "thành công có hồ sơ mới");
        Eq("Tên Mới", result.Value?.FullName, "trả hồ sơ do máy chủ xác nhận");
        Eq(ApiUserService.ProfileUpdatedMessage, result.Message, "thông báo thành công như bản mock");

        Eq(HttpMethod.Put, stub.Requests[0].Method, "dùng PUT");
        Eq("/api/me", stub.Requests[0].RequestUri?.AbsolutePath, "đúng route CONTRACT_MAPPING #7");
        using var body = JsonDocument.Parse(stub.Bodies[0]);
        var names = body.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Check(names.SequenceEqual(["email", "fullName", "phone"]), "thân JSON camelCase gồm fullName, email, phone", string.Join(",", names));
        Eq("Tên Mới", body.RootElement.GetProperty("fullName").GetString(), "họ tên đã cắt khoảng trắng");
        Eq("0987654321", body.RootElement.GetProperty("phone").GetString(), "số điện thoại đã bỏ khoảng trắng");
        Eq(JsonValueKind.Null, body.RootElement.GetProperty("email").ValueKind, "email null = giữ nguyên (UI không cho đổi email)");
        Check(stub.Bodies[0].IndexOf("userId", StringComparison.OrdinalIgnoreCase) < 0, "không gửi UserId (danh tính lấy từ JWT, NFR-06)");

        var clearStub = Respond(HttpStatusCode.OK, Dto(phone: null));
        var (clear, _, _) = New(clearStub);
        Await(clear.UpdateProfileAsync("7", "Tên", "   "));
        using var clearBody = JsonDocument.Parse(clearStub.Bodies[0]);
        Eq(JsonValueKind.Null, clearBody.RootElement.GetProperty("phone").ValueKind, "số điện thoại trống → null (xóa số)");

        var (nullName, _, _) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.")));
        var nullResult = Await(nullName.UpdateProfileAsync("7", null!, null!));
        Check(!nullResult.Success, "họ tên/điện thoại null không ném lỗi, để máy chủ báo 400");
    }

    // ---------- Đổi mật khẩu ----------

    private static void ChangePassword()
    {
        Group("FE-101 · ChangePasswordAsync");

        var stub = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var (service, _, log) = New(stub);
        var result = Await(service.ChangePasswordAsync("7", " cu cu cu ", "Moi moi 1!"));

        Check(result.Success, "200 thân rỗng: thành công");
        Eq(ApiUserService.PasswordChangedMessage, result.Message, "thông báo thành công như bản mock");
        Eq(HttpMethod.Put, stub.Requests[0].Method, "dùng PUT");
        Eq("/api/me/password", stub.Requests[0].RequestUri?.AbsolutePath, "đúng route CONTRACT_MAPPING #8");
        using var body = JsonDocument.Parse(stub.Bodies[0]);
        var names = body.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Check(names.SequenceEqual(["currentPassword", "newPassword"]), "thân JSON chỉ có currentPassword và newPassword", string.Join(",", names));
        Eq(" cu cu cu ", body.RootElement.GetProperty("currentPassword").GetString(), "mật khẩu giữ nguyên, không cắt khoảng trắng");
        Eq("Moi moi 1!", body.RootElement.GetProperty("newPassword").GetString(), "mật khẩu mới giữ nguyên");
        Eq(0, log.Count, "thành công: không toast, không đổi phiên");

        var (wrong, _, wrongLog) = New(Respond(HttpStatusCode.Conflict,
            Error(409, "Mật khẩu hiện tại không đúng.", ApiErrorCodes.WrongCurrentPassword)));
        var wrongResult = Await(wrong.ChangePasswordAsync("7", "sai", "Moi moi 1!"));
        Check(!wrongResult.Success && wrongResult.ErrorCode == ApiErrorCodes.WrongCurrentPassword, "409 WRONG_CURRENT_PASSWORD: thất bại kèm mã");
        Eq("Mật khẩu hiện tại không đúng.", wrongResult.Message, "thông báo của server");
        Check(wrongResult.Message!.Contains("hiện tại"), "thông báo chứa 'hiện tại' nên AccountViewModel đặt lỗi cạnh ô mật khẩu hiện tại");
        Check(wrongLog.Count == 1 && wrongLog[0].Contains("Sai mật khẩu hiện tại"), "409: toast theo Code (handler dùng chung)", string.Join("|", wrongLog));

        var fields = new Dictionary<string, string[]> { ["NewPassword"] = ["Mật khẩu mới tối thiểu 8 ký tự."] };
        var (bad, _, badLog) = New(Respond(HttpStatusCode.BadRequest,
            Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed, fields)));
        var badResult = Await(bad.ChangePasswordAsync("7", "cu", "ngan"));
        Check(!badResult.Success && badResult.FieldErrors?["NewPassword"][0] == "Mật khẩu mới tối thiểu 8 ký tự.", "400: mang FieldErrors cho form");
        Eq(0, badLog.Count, "400 có FieldErrors: không toast (form hiện cạnh ô nhập)");
    }

    // ---------- Chỉ hồ sơ của chính mình ----------

    private static void SelfOnlyGuard()
    {
        Group("FE-101 · Rào: chỉ sửa hồ sơ của chính người đang đăng nhập (NFR-06)");

        var stub = Respond(HttpStatusCode.OK, Dto());
        var (service, _, _) = New(stub);

        var update = Await(service.UpdateProfileAsync("8", "Tên", "0912345678"));
        var password = Await(service.ChangePasswordAsync("8", "cu", "Moi moi 1!"));
        var read = Await(service.GetUserAsync("8"));
        Check(!update.Success && update.Message == ApiUserService.NotYourProfileMessage, "sửa hồ sơ người khác: bị chặn");
        Check(!password.Success && password.Message == ApiUserService.NotYourProfileMessage, "đổi mật khẩu người khác: bị chặn");
        Check(!read.Success, "xem hồ sơ người khác: chưa hỗ trợ (BE-105)");
        Eq(0, stub.Requests.Count, "bị chặn thì không gọi API");

        foreach (var bad in new[] { "", " ", "abc", "-1", "0", "7.0", "2147483648", "AD0001" })
        {
            var r = Await(service.UpdateProfileAsync(bad, "Tên", ""));
            Check(!r.Success && r.Message == ApiUserService.InvalidIdMessage, $"id không hợp lệ '{bad}': thất bại, không gọi API");
        }

        Eq(0, stub.Requests.Count, "id sai không bao giờ thành request");

        var (signedOut, _, _) = New(stub, signedInAs: null);
        var anonymous = Await(signedOut.UpdateProfileAsync("7", "Tên", ""));
        Check(!anonymous.Success && stub.Requests.Count == 0, "chưa đăng nhập: bị chặn, không gọi API");
    }

    // ---------- Lỗi ----------

    private static void Failures()
    {
        Group("FE-101 · Lỗi → kết quả cho màn Tài khoản");

        var (s401, _, l401) = New(Respond(HttpStatusCode.Unauthorized, Error(401, "Phiên hết hạn.")));
        var r401 = Await(s401.GetUserAsync("7"));
        Check(!r401.Success && r401.Value is null, "401: thất bại, không trả hồ sơ rỗng như thể không tìm thấy");
        Check(l401.Contains("signed-out"), "401 khi đang đăng nhập: đăng xuất (xử lý chung)");

        var (s403, _, l403) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked)));
        var r403 = Await(s403.UpdateProfileAsync("7", "Tên", ""));
        Check(!r403.Success && r403.ErrorCode == ApiErrorCodes.AccountLocked, "403 ACCOUNT_LOCKED: thất bại kèm mã");
        Check(l403.Contains("signed-out"), "403 khóa khi đang đăng nhập: báo rồi đăng xuất");

        var (s409, _, l409) = New(Respond(HttpStatusCode.Conflict, Error(409, "Email này đã được dùng bởi một tài khoản khác.", ApiErrorCodes.DuplicateEmail)));
        var r409 = Await(s409.UpdateProfileAsync("7", "Tên", ""));
        Check(!r409.Success && r409.ErrorCode == ApiErrorCodes.DuplicateEmail, "409 DUPLICATE_EMAIL: thất bại kèm mã");
        Check(l409.Count == 1 && l409[0].Contains("Email đã được dùng"), "409: toast theo Code", string.Join("|", l409));

        var fields = new Dictionary<string, string[]> { ["FullName"] = ["Nhập họ tên."], ["Phone"] = ["Số điện thoại gồm 9 đến 15 chữ số."] };
        var (s400, _, l400) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed, fields)));
        var r400 = Await(s400.UpdateProfileAsync("7", "", "abc"));
        Check(!r400.Success && r400.FieldErrors is { Count: 2 }, "400: FieldErrors theo trường được giữ lại");
        Eq("Nhập họ tên.", r400.FieldErrors?["FullName"][0], "FieldErrors.FullName");
        Eq(0, l400.Count, "400 có FieldErrors: không toast");

        var (s500, _, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>stack trace bí mật</html>")
        })));
        var r500 = Await(s500.GetUserAsync("7"));
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "500: thông báo chung, không lộ nội dung máy chủ");

        var (net, _, _) = New(new StubHandler(_ => throw new HttpRequestException("mất mạng")));
        Eq(ApiFailure.NetworkMessage, Await(net.ChangePasswordAsync("7", "cu", "Moi moi 1!")).Message, "mất mạng: thông báo kết nối");

        var (empty, _, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(string.Empty, Encoding.UTF8, "application/json")
        })));
        Check(!Await(empty.GetUserAsync("7")).Success, "thân rỗng khi cần hồ sơ: thất bại, không giả 'không tìm thấy'");
    }

    // ---------- Phần quản trị chưa nối ----------

    private static AdminUserDto AdminDto(
        int id, string code, string fullName, ContractRole role = ContractRole.Reader, ContractStatus status = ContractStatus.Active,
        string? lockReason = null, DateTimeOffset? lockedAt = null)
        => new()
        {
            UserId = id,
            UserCode = code,
            FullName = fullName,
            Email = $"u{id}@uit.edu.vn",
            Phone = "0912345678",
            Role = role,
            Status = status,
            CreatedAt = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero),
            LockReason = lockReason,
            LockedAt = lockedAt
        };

    private static LIBERO.Contracts.Common.PagedResult<AdminUserDto> AdminPage(int total, int page, int pageSize, params AdminUserDto[] items)
        => new() { Items = items, Page = page, PageSize = pageSize, TotalCount = total };

    private static string Query(HttpRequestMessage request) => request.RequestUri!.Query;

    private static void AdminList()
    {
        Group("BE-105 · GetUsersAsync: GET /api/admin/users → PagedResult<LibraryUser>");

        var locked = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
        var stub = Respond(HttpStatusCode.OK, AdminPage(25, 2, 10,
            AdminDto(11, "22000001", "Nguyễn Văn An"),
            AdminDto(12, "NV0007", "Lê Thủ Thư", ContractRole.Librarian),
            AdminDto(13, "22000002", "Bị Khóa", status: ContractStatus.Locked, lockReason: "Đăng nhập sai 5 lần liên tiếp", lockedAt: locked)));
        var (service, _, _) = New(stub);

        var result = Await(service.GetUsersAsync(new UserQuery("  nguyễn ", UiRole.Reader, AccountStatus.Active, 2, 10)));

        Check(result.Success && result.Value is not null, "200: thành công");
        var page = result.Value!;
        Eq(25, page.TotalCount, "TotalCount lấy từ server (phân trang phía server)");
        Eq(2, page.Page, "Page");
        Eq(10, page.PageSize, "PageSize");
        Eq(3, page.Items.Count, "số dòng");

        var first = page.Items[0];
        Eq("11", first.Id, "id int 11 → string \"11\"");
        Eq("Nguyễn Văn An", first.FullName, "họ tên");
        Eq("u11@uit.edu.vn", first.Email, "email");
        Eq("0912345678", first.Phone, "số điện thoại");
        Eq(UiRole.Reader, first.Role, "Reader");
        Check(first.IsActive && first.LockReason == string.Empty && first.LockedAt is null, "Active: không có lý do khóa");
        Eq(UiRole.Librarian, page.Items[1].Role, "Librarian → Librarian");
        var lockedUser = page.Items[2];
        Check(!lockedUser.IsActive && lockedUser.Status == AccountStatus.Locked, "Locked → IsActive = false");
        Eq("Đăng nhập sai 5 lần liên tiếp", lockedUser.LockReason, "lý do khóa (BR-30)");
        Eq(locked.LocalDateTime, lockedUser.LockedAt, "LockedAt đổi UTC → giờ máy");

        Eq(HttpMethod.Get, stub.Requests[0].Method, "GET");
        Eq("/api/admin/users", stub.Requests[0].RequestUri!.AbsolutePath, "route");
        var q = Query(stub.Requests[0]);
        Check(q.Contains("query=n") && q.Contains("role=Reader") && q.Contains("status=Active") && q.Contains("page=2") && q.Contains("pageSize=10"),
            "query string gửi đủ bộ lọc và phân trang", q);
        Check(q.Contains(Uri.EscapeDataString("nguyễn")), "từ khóa được cắt khoảng trắng và mã hóa URL", q);

        foreach (var (ui, name) in new[] { (UiRole.Librarian, "Librarian"), (UiRole.Admin, "Admin") })
        {
            var s = Respond(HttpStatusCode.OK, AdminPage(0, 1, 20));
            var (svc, _, _) = New(s);
            Await(svc.GetUsersAsync(new UserQuery(Role: ui, Status: AccountStatus.Locked)));
            Check(Query(s.Requests[0]).Contains($"role={name}") && Query(s.Requests[0]).Contains("status=Locked"), $"role {name}, status Locked → query", Query(s.Requests[0]));
        }

        var plain = Respond(HttpStatusCode.OK, AdminPage(0, 1, 20));
        var (plainSvc, _, _) = New(plain);
        Await(plainSvc.GetUsersAsync(new UserQuery()));
        var pq = Query(plain.Requests[0]);
        Check(!pq.Contains("query=") && !pq.Contains("role=") && !pq.Contains("status="), "không lọc: không gửi query/role/status", pq);

        var big = Respond(HttpStatusCode.OK, AdminPage(0, 1, 100));
        var (bigSvc, _, _) = New(big);
        Await(bigSvc.GetUsersAsync(new UserQuery(Page: 0, PageSize: 500)));
        var bq = Query(big.Requests[0]);
        Check(bq.Contains("page=1") && bq.Contains("pageSize=100"), "Page < 1 → 1, PageSize > 100 → 100 (không để server trả 400)", bq);

        var (nullItems, _, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"items\":null,\"page\":1,\"pageSize\":20,\"totalCount\":0}", Encoding.UTF8, "application/json")
        })));
        var bad = Await(nullItems.GetUsersAsync(new UserQuery()));
        Check(!bad.Success && bad.Message == ApiUserService.InvalidListMessage, "Items null: thất bại, không giả danh sách rỗng");

        var (missing, _, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"page\":1}", Encoding.UTF8, "application/json")
        })));
        Check(!Await(missing.GetUsersAsync(new UserQuery())).Success, "thân thiếu Items: thất bại");
    }

    private static void AdminSummary()
    {
        Group("BE-105 · GetSummaryAsync: tổng số và số bị khóa từ TotalCount");

        var stub = new StubHandler(request => Task.FromResult(Json(HttpStatusCode.OK,
            Query(request).Contains("status=Locked") ? AdminPage(3, 1, 1, AdminDto(1, "22000001", "A", status: ContractStatus.Locked, lockReason: "x", lockedAt: DateTimeOffset.UtcNow))
                                                      : AdminPage(42, 1, 1, AdminDto(1, "22000001", "A")))));
        var (service, _, _) = New(stub);

        var result = Await(service.GetSummaryAsync());

        Check(result.Success && result.Value is { TotalUsers: 42, LockedUsers: 3 }, "UserSummary(42, 3)", result.Value?.ToString());
        Eq(2, stub.Requests.Count, "hai lần gọi danh sách");
        Check(stub.Requests.All(r => Query(r).Contains("pageSize=1")), "mỗi lần chỉ lấy một dòng (chỉ cần TotalCount)");

        var (failing, _, _) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Bạn không có quyền thực hiện thao tác này.")));
        var fail = Await(failing.GetSummaryAsync());
        Check(!fail.Success && fail.Message == "Bạn không có quyền thực hiện thao tác này.", "403: thất bại kèm thông báo của server");
    }

    private static void AdminCreate()
    {
        Group("BE-105 · CreateAsync: POST /api/admin/users");

        var created = AdminDto(21, "NV0008", "Thủ Thư Mới", ContractRole.Librarian);
        var stub = Respond(HttpStatusCode.Created, created);
        var (service, _, _) = New(stub);

        var result = Await(service.CreateAsync(new UserDraft("  Thủ Thư Mới ", " tt@uit.edu.vn ", UiRole.Librarian, "0912345678", " MatKhauTam#1 ", true)));

        Check(result.Success && result.Value is not null, "201: thành công");
        Eq("21", result.Value!.Id, "id int → string");
        Eq(UiRole.Librarian, result.Value.Role, "vai trò Librarian");
        Eq("Đã tạo tài khoản NV0008 cho Thủ Thư Mới.", result.Message, "thông báo nêu mã người dùng do server sinh");

        Eq(HttpMethod.Post, stub.Requests[0].Method, "POST");
        Eq("/api/admin/users", stub.Requests[0].RequestUri!.AbsolutePath, "route");
        using var doc = JsonDocument.Parse(stub.Bodies[0]);
        var body = doc.RootElement;
        Eq("Thủ Thư Mới", body.GetProperty("fullName").GetString(), "FullName cắt khoảng trắng");
        Eq("tt@uit.edu.vn", body.GetProperty("email").GetString(), "Email cắt khoảng trắng");
        Eq("Librarian", body.GetProperty("role").GetString(), "Role là chuỗi PascalCase");
        Eq(" MatKhauTam#1 ", body.GetProperty("temporaryPassword").GetString(), "mật khẩu tạm gửi nguyên văn");
        Check(body.GetProperty("sendActivationEmail").GetBoolean(), "SendActivationEmail được gửi");
        Check(!body.TryGetProperty("userCode", out _) && !body.TryGetProperty("phone", out _), "không gửi mã người dùng (server sinh) và số điện thoại (hợp đồng không có)");

        foreach (var (ui, name) in new[] { (UiRole.Reader, "Reader"), (UiRole.Admin, "Admin") })
        {
            var s = Respond(HttpStatusCode.Created, AdminDto(22, "X", "Y"));
            var (svc, _, _) = New(s);
            Await(svc.CreateAsync(new UserDraft("Y", "y@uit.edu.vn", ui, "", "MatKhauTam#1", false)));
            using var d = JsonDocument.Parse(s.Bodies[0]);
            Eq(name, d.RootElement.GetProperty("role").GetString(), $"vai trò UI {ui} → {name}");
            Check(!d.RootElement.GetProperty("sendActivationEmail").GetBoolean(), "SendActivationEmail = false được giữ");
        }

        var noPassword = Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed,
            new Dictionary<string, string[]> { ["TemporaryPassword"] = ["Mật khẩu tối thiểu 8 ký tự."] }));
        var (np, _, _) = New(noPassword);
        var rNp = Await(np.CreateAsync(new UserDraft("A", "a@b.vn", UiRole.Reader, "", null, false)));
        using var npDoc = JsonDocument.Parse(noPassword.Bodies[0]);
        Eq(string.Empty, npDoc.RootElement.GetProperty("temporaryPassword").GetString(), "thiếu mật khẩu tạm: gửi chuỗi rỗng để server báo lỗi theo trường");
        Check(!rNp.Success && rNp.FieldErrors?["TemporaryPassword"][0] == "Mật khẩu tối thiểu 8 ký tự.", "400: FieldErrors.TemporaryPassword được giữ lại");
    }

    private static void AdminFailures()
    {
        Group("BE-105 · Lỗi → kết quả cho màn Quản lý người dùng");

        var draft = new UserDraft("Tên", "a@b.vn", UiRole.Reader, "", "MatKhauTam#1", false);

        var (dup, _, logDup) = New(Respond(HttpStatusCode.Conflict, Error(409, "Email này đã được dùng bởi một tài khoản khác.", ApiErrorCodes.DuplicateEmail)));
        var rDup = Await(dup.CreateAsync(draft));
        Check(!rDup.Success && rDup.ErrorCode == ApiErrorCodes.DuplicateEmail, "409 DUPLICATE_EMAIL: thất bại kèm mã");
        Check(logDup.Count == 1 && logDup[0].Contains("Email đã được dùng"), "409: toast theo Code", string.Join("|", logDup));

        var (f403, _, l403) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Bạn không có quyền thực hiện thao tác này.")));
        var r403 = Await(f403.GetUsersAsync(new UserQuery()));
        Check(!r403.Success && r403.Message == "Bạn không có quyền thực hiện thao tác này.", "403 (không phải Admin): thất bại kèm thông báo của server");
        Check(!l403.Contains("signed-out"), "403 sai vai trò: không đăng xuất");

        var (lock403, _, lockLog) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked)));
        Await(lock403.GetUsersAsync(new UserQuery()));
        Check(lockLog.Contains("signed-out"), "403 ACCOUNT_LOCKED: báo rồi đăng xuất");

        var (f401, _, l401) = New(Respond(HttpStatusCode.Unauthorized, Error(401, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.")));
        var r401 = Await(f401.CreateAsync(draft));
        Check(!r401.Success, "401: thất bại");
        Check(l401.Contains("signed-out"), "401: về đăng nhập (xử lý chung)");

        var (f400, _, l400) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed,
            new Dictionary<string, string[]> { ["PageSize"] = ["Số dòng mỗi trang không được vượt quá 100."] })));
        var r400 = Await(f400.GetUsersAsync(new UserQuery()));
        Check(!r400.Success && r400.FieldErrors is { Count: 1 }, "400: FieldErrors được giữ lại");
        Eq(0, l400.Count, "400 có FieldErrors: không toast");

        var (f500, _, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>stack trace bí mật</html>")
        })));
        var r500 = Await(f500.GetUsersAsync(new UserQuery()));
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "500: thông báo chung, không lộ nội dung máy chủ");

        var (net, _, _) = New(new StubHandler(_ => throw new HttpRequestException("mất mạng")));
        Eq(ApiFailure.NetworkMessage, Await(net.CreateAsync(draft)).Message, "mất mạng: thông báo kết nối");
    }

    private static void AdminUpdateLock()
    {
        Group("FE-105 · Sửa/khóa/mở khóa: PUT /api/admin/users/{id}[/lock] → LibraryUser");

        // ---- Sửa ----
        var updated = Dto(id: 9, fullName: "Tên Mới", role: ContractRole.Librarian);
        var stub = Respond(HttpStatusCode.OK, updated);
        var (service, _, _) = New(stub);
        var draft = new UserDraft("  Tên Mới ", " Moi@B.vn ", UiRole.Librarian, "0912345678", null, false);

        var res = Await(service.UpdateAsync("9", draft));
        Check(res.Success && res.Value!.Id == "9" && res.Value.FullName == "Tên Mới" && res.Value.Role == UiRole.Librarian, "sửa: 200 → LibraryUser đã cập nhật");
        Eq("Đã cập nhật Tên Mới.", res.Message, "sửa: thông báo thành công");
        Eq("PUT /api/admin/users/9", $"{stub.Requests.Single().Method} {stub.Requests.Single().RequestUri!.AbsolutePath}", "sửa: PUT đúng route với id số");
        using (var body = JsonDocument.Parse(stub.Bodies.Single()))
        {
            Eq("Tên Mới", body.RootElement.GetProperty("fullName").GetString(), "sửa: body.fullName đã cắt khoảng trắng");
            Eq("Moi@B.vn", body.RootElement.GetProperty("email").GetString(), "sửa: body.email đã cắt khoảng trắng");
            Eq("Librarian", body.RootElement.GetProperty("role").GetString(), "sửa: body.role");
            Check(!body.RootElement.TryGetProperty("phone", out _), "sửa: không gửi số điện thoại (hợp đồng không có)");
        }

        // ---- Khóa ----
        var lockedDto = Dto(id: 9, fullName: "Tên Mới", status: ContractStatus.Locked);
        var lockStub = Respond(HttpStatusCode.OK, lockedDto);
        var (lockSvc, _, _) = New(lockStub);
        var locked = Await(lockSvc.LockAsync("9", "  Vi phạm nội quy "));
        Check(locked.Success && !locked.Value!.IsActive, "khóa: 200 → IsActive = false");
        Eq("Đã khóa tài khoản Tên Mới.", locked.Message, "khóa: thông báo thành công");
        Eq("PUT /api/admin/users/9/lock", $"{lockStub.Requests.Single().Method} {lockStub.Requests.Single().RequestUri!.AbsolutePath}", "khóa: PUT đúng route");
        using (var body = JsonDocument.Parse(lockStub.Bodies.Single()))
        {
            Eq(true, body.RootElement.GetProperty("isLocked").GetBoolean(), "khóa: body.isLocked = true");
            Eq("Vi phạm nội quy", body.RootElement.GetProperty("reason").GetString(), "khóa: body.reason đã cắt khoảng trắng");
        }

        var blankStub = Respond(HttpStatusCode.OK, lockedDto);
        var (blankSvc, _, _) = New(blankStub);
        var blank = Await(blankSvc.LockAsync("9", "   "));
        Check(!blank.Success && blank.Message == ApiUserService.LockReasonRequiredMessage && blankStub.Requests.Count == 0, "khóa: lý do trống bị chặn, không gọi API");

        // ---- Mở khóa ----
        var unlockStub = Respond(HttpStatusCode.OK, Dto(id: 9, fullName: "Tên Mới"));
        var (unlockSvc, _, _) = New(unlockStub);
        var unlocked = Await(unlockSvc.UnlockAsync("9"));
        Check(unlocked.Success && unlocked.Value!.IsActive, "mở khóa: 200 → IsActive = true");
        Eq("Đã mở khóa tài khoản Tên Mới.", unlocked.Message, "mở khóa: thông báo thành công");
        using (var body = JsonDocument.Parse(unlockStub.Bodies.Single()))
        {
            Eq(false, body.RootElement.GetProperty("isLocked").GetBoolean(), "mở khóa: body.isLocked = false");
            Check(body.RootElement.GetProperty("reason").ValueKind == JsonValueKind.Null, "mở khóa: không gửi lý do");
        }

        // ---- Id sai: không gọi API ----
        var badStub = Respond(HttpStatusCode.OK, updated);
        var (badSvc, _, _) = New(badStub);
        foreach (var bad in new[] { "", "abc", "0", "-1", "AD0001", "2147483648" })
        {
            Check(!Await(badSvc.UpdateAsync(bad, draft)).Success && !Await(badSvc.LockAsync(bad, "x")).Success && !Await(badSvc.UnlockAsync(bad)).Success,
                $"id '{bad}' không hợp lệ → thất bại cả ba thao tác");
        }
        Eq(0, badStub.Requests.Count, "id sai: không gọi API");

        // ---- Máy chủ trả người khác ----
        var (mismatch, _, _) = New(Respond(HttpStatusCode.OK, Dto(id: 77)));
        Check(Await(mismatch.UpdateAsync("9", draft)).Message == ApiUserService.AdminResponseMismatchMessage, "sửa: phản hồi sai người → thông báo của thao tác Admin");
        Check(Await(mismatch.LockAsync("9", "x")).Message == ApiUserService.AdminResponseMismatchMessage, "khóa: phản hồi sai người → thông báo của thao tác Admin");
        Check(ApiUserService.AdminResponseMismatchMessage != ApiUserService.InvalidResponseMessage && !ApiUserService.AdminResponseMismatchMessage.Contains("đăng nhập lại"),
            "thông báo sai người của Admin không nhắc đăng nhập lại (khác của /api/me)");

        AdminUpdateLockFailures(draft);
    }

    private static void AdminUpdateLockFailures(UserDraft draft)
    {
        Group("FE-105 · Sửa/khóa/mở khóa: 400/401/403/404/409/500/mất mạng → kết quả cho màn Quản lý người dùng");

        var (role400, _, roleLog) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại các trường nhập liệu.", ApiErrorCodes.ValidationFailed,
            new Dictionary<string, string[]> { ["Role"] = ["Độc giả còn sách đang mượn, đơn đặt giữ hoặc nợ phạt nên chưa thể đổi vai trò."] })));
        var r400 = Await(role400.UpdateAsync("9", draft));
        Check(!r400.Success && r400.Message!.StartsWith("Độc giả còn sách đang mượn") && r400.FieldErrors!.ContainsKey("Role"),
            "sửa 400 FieldErrors.Role: Message là thông báo của trường, FieldErrors vẫn giữ");
        Eq(0, roleLog.Count, "sửa 400 có FieldErrors: không toast thêm");

        var (create400, _, _) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại các trường nhập liệu.", ApiErrorCodes.ValidationFailed,
            new Dictionary<string, string[]> { ["TemporaryPassword"] = ["Mật khẩu tối thiểu 8 ký tự."] })));
        var rCreate = Await(create400.CreateAsync(new UserDraft("Tên", "a@b.vn", UiRole.Reader, "", "MatKhauTam#1", false)));
        Check(!rCreate.Success && rCreate.Message == "Mật khẩu tối thiểu 8 ký tự." && rCreate.FieldErrors!.ContainsKey("TemporaryPassword"),
            "thêm 400 FieldErrors: Message là thông báo của trường (hộp thoại Thêm hiện được), FieldErrors vẫn giữ");

        var (reason400, _, _) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed,
            new Dictionary<string, string[]> { ["Reason"] = ["Tối đa 255 ký tự."] })));
        Check(Await(reason400.LockAsync("9", "x")).FieldErrors!.ContainsKey("Reason"), "khóa 400: giữ FieldErrors.Reason");

        var (self, _, selfLog) = New(Respond(HttpStatusCode.Conflict, Error(409, "Không thể tự khóa tài khoản Admin đang đăng nhập.", ApiErrorCodes.CannotLockSelf)));
        var rSelf = Await(self.LockAsync("9", "x"));
        Check(!rSelf.Success && rSelf.ErrorCode == ApiErrorCodes.CannotLockSelf && rSelf.Message == "Không thể tự khóa tài khoản Admin đang đăng nhập.", "khóa 409 CANNOT_LOCK_SELF: giữ Code và Message");
        Check(selfLog.Count == 1, "409: toast theo Code (xử lý chung)", string.Join("|", selfLog));

        var (dup, _, _) = New(Respond(HttpStatusCode.Conflict, Error(409, "Email này đã được dùng bởi một tài khoản khác.", ApiErrorCodes.DuplicateEmail)));
        var rDup = Await(dup.UpdateAsync("9", draft));
        Check(!rDup.Success && rDup.ErrorCode == ApiErrorCodes.DuplicateEmail && rDup.Message!.StartsWith("Email"), "sửa 409 DUPLICATE_EMAIL: Message bắt đầu bằng 'Email' để hộp thoại gắn vào ô email");

        var (nf, _, _) = New(Respond(HttpStatusCode.NotFound, Error(404, "Không tìm thấy tài khoản.")));
        Check(!Await(nf.UnlockAsync("9")).Success && Await(nf.UpdateAsync("9", draft)).Message == "Không tìm thấy tài khoản.", "404: thất bại giữ thông báo");

        var (f401, _, l401) = New(Respond(HttpStatusCode.Unauthorized, Error(401, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.")));
        Check(!Await(f401.UpdateAsync("9", draft)).Success && l401.Contains("signed-out"), "401: thất bại và về đăng nhập");

        var (f403, _, l403) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Bạn không có quyền thực hiện thao tác này.")));
        Check(!Await(f403.LockAsync("9", "x")).Success && !l403.Contains("signed-out"), "403 sai vai trò: thất bại, không đăng xuất");

        var (lock403, _, lockLog) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked)));
        Await(lock403.UnlockAsync("9"));
        Check(lockLog.Contains("signed-out"), "403 ACCOUNT_LOCKED: báo rồi đăng xuất");

        var (f500, _, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))));
        Eq(ApiFailure.ServerMessage, Await(f500.UpdateAsync("9", draft)).Message, "500: thông báo chung");

        var (net, _, _) = New(new StubHandler(_ => throw new HttpRequestException("mất mạng")));
        Eq(ApiFailure.NetworkMessage, Await(net.LockAsync("9", "x")).Message, "mất mạng: thông báo kết nối");
    }

    private static void UserEditorDialogIntegration()
    {
        Group("FE-105 · UserEditorDialogViewModel (không đổi) hiện lỗi D-13/D-14/email trùng từ API đúng chỗ");

        var target = new LibraryUser { Id = "9", FullName = "Độc Giả", Email = "dg@uit.edu.vn", Role = UiRole.Reader };

        var (svcRole, _, _) = New(Respond(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại các trường nhập liệu.",
            ApiErrorCodes.ValidationFailed, new Dictionary<string, string[]> { ["Role"] = ["Độc giả còn sách đang mượn, đơn đặt giữ hoặc nợ phạt nên chưa thể đổi vai trò."] })));
        var roleDialog = new UserEditorDialogViewModel(svcRole, target, "1") { FullName = "Độc Giả", Email = "dg@uit.edu.vn" };
        bool? closed = null; roleDialog.CloseRequested += r => closed = r;
        roleDialog.SaveCommand.Execute(null); Phase7VmTests.WaitFor(() => roleDialog.HasFormError);
        Check(closed == null && roleDialog.FormError.StartsWith("Độc giả còn sách đang mượn"), "D-14: thông báo của server hiện ở FormError, hộp thoại không đóng", roleDialog.FormError);

        var (svcDup, _, _) = New(Respond(HttpStatusCode.Conflict, Error(409, "Email này đã được dùng bởi một tài khoản khác.", ApiErrorCodes.DuplicateEmail)));
        var dupDialog = new UserEditorDialogViewModel(svcDup, target, "1") { FullName = "Độc Giả", Email = "trung@uit.edu.vn" };
        dupDialog.SaveCommand.Execute(null); Phase7VmTests.WaitFor(() => dupDialog.EmailError.Length > 0);
        Check(dupDialog.EmailError.StartsWith("Email này đã được dùng"), "email trùng: báo ở ô Email", dupDialog.EmailError);

        var (svcOk, _, _) = New(Respond(HttpStatusCode.OK, Dto(id: 9, fullName: "Tên Đã Sửa")));
        var okDialog = new UserEditorDialogViewModel(svcOk, target, "1") { FullName = "Tên Đã Sửa", Email = "dg@uit.edu.vn" };
        bool? okClosed = null; okDialog.CloseRequested += r => okClosed = r;
        okDialog.SaveCommand.Execute(null); Phase7VmTests.WaitFor(() => okClosed != null);
        Check(okClosed == true && okDialog.Saved?.FullName == "Tên Đã Sửa" && okDialog.SavedMessage == "Đã cập nhật Tên Đã Sửa.", "lưu thành công: đóng hộp thoại, trả người dùng đã sửa");
    }

    // ---------- Màn Tài khoản (ViewModel không đổi) ----------

    private static void AccountViewModelIntegration()
    {
        Group("FE-101 · AccountViewModel dùng ApiUserService mà không đổi ViewModel");

        var calls = new List<string>();
        var stub = new StubHandler(request =>
        {
            calls.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
            return Task.FromResult(request.RequestUri.AbsolutePath == "/api/me/password"
                ? new HttpResponseMessage(HttpStatusCode.OK)
                : Json(HttpStatusCode.OK, Dto(fullName: "Tên Đã Lưu", phone: "0987654321")));
        });
        var (service, session, _) = New(stub);
        var toasts = new List<string>();
        var vm = new AccountViewModel(service, new MockLoanService(), session, new RecordingToasts(toasts));
        Phase7VmTests.WaitFor(() => vm.Email.Length > 0);
        Eq("anh@uit.edu.vn", vm.Email, "màn Tài khoản tải hồ sơ qua GET /me");
        Eq("7", vm.UserId, "UserId vẫn là id số của API (dùng để gọi dịch vụ)");
        Eq("22520001", vm.UserCode, "FE-105 · BR-26: dòng \"Mã người dùng\" hiện mã thẻ, không phải id số");
        Eq("079200000001", vm.IdentityNumber, "FE-105: hiện số CCCD/thẻ SV");
        Check(vm.HasIdentityNumber, "có CCCD/thẻ SV thì hiện dòng tương ứng");

        vm.FullName = "Tên Đã Lưu";
        vm.Phone = "0987654321";
        vm.SaveProfileCommand.Execute(null);
        Phase7VmTests.WaitFor(() => calls.Contains("PUT /api/me"));
        Phase7VmTests.WaitFor(() => vm.DisplayName == "Tên Đã Lưu");
        Eq("Tên Đã Lưu", vm.DisplayName, "lưu hồ sơ qua PUT /me rồi hiển thị hồ sơ máy chủ trả về");

        vm.CurrentPassword = "MatKhauCu1";
        vm.NewPassword = "MatKhauMoi1";
        vm.ConfirmPassword = "MatKhauMoi1";
        vm.ChangePasswordCommand.Execute(null);
        Phase7VmTests.WaitFor(() => calls.Contains("PUT /api/me/password"));
        Phase7VmTests.WaitFor(() => toasts.Any(t => t.Contains("Mật khẩu")));
        Check(toasts.Any(t => t.Contains(ApiUserService.PasswordChangedMessage)), "đổi mật khẩu xong: toast thành công", string.Join("|", toasts));
    }

    // ---------- Mã người dùng và CCCD trên giao diện (FE-105, BR-26) ----------

    private static void DisplayCodes()
    {
        Group("FE-105 · BR-26 · Mã thẻ và CCCD hiển thị ở bảng quản trị, hồ sơ nhân viên");

        var reader = ApiUserService.MapAdmin(new AdminUserDto
        {
            UserId = 10, UserCode = "22520007", FullName = "Sinh Viên Mới", Email = "24520085@gm.uit.edu.vn",
            IdentityNumber = " 24520085 ", Role = ContractRole.Reader, Status = ContractStatus.Active,
            CreatedAt = new DateTimeOffset(2026, 12, 11, 8, 29, 30, TimeSpan.Zero)
        });
        var readerRow = new LIBERO.ViewModels.Admin.UserRowViewModel(reader, isCurrentUser: false);
        Eq("10", readerRow.Id, "dòng quản trị: Id vẫn là id số để gọi khóa/sửa");
        Eq("22520007", readerRow.Code, "cột \"Mã\" hiện mã thẻ 22520007, không phải id 10");
        Eq("24520085", readerRow.IdentityNumberText, "cột CCCD/Thẻ SV hiện số đã cắt khoảng trắng");

        var librarian = ApiUserService.MapAdmin(new AdminUserDto
        {
            UserId = 8, UserCode = "NV0008", FullName = "Thủ Thư Mới", Email = "ttmoi@uit.edu.vn",
            IdentityNumber = null, Role = ContractRole.Librarian, Status = ContractStatus.Active,
            CreatedAt = new DateTimeOffset(2026, 12, 10, 1, 0, 0, TimeSpan.Zero)
        });
        var librarianRow = new LIBERO.ViewModels.Admin.UserRowViewModel(librarian, isCurrentUser: false);
        Eq("NV0008", librarianRow.Code, "nhân viên: cột \"Mã\" hiện NV0008");
        Eq(string.Empty, librarian.IdentityNumber, "IdentityNumber null → chuỗi rỗng");
        Eq("—", librarianRow.IdentityNumberText, "nhân viên không có CCCD: hiện \"—\"");

        var staffDialog = new StaffProfileDialogViewModel(librarian, new MockUserService(), new RecordingToasts([]));
        Eq("NV0008", staffDialog.UserCode, "hộp thoại hồ sơ nhân viên hiện mã NV0008");

        // Mock dùng mã thẻ làm Id và không đặt UserCode: mã hiển thị phải giữ nguyên như trước.
        var mockUser = new LibraryUser { Id = "22520001", FullName = "Lê Minh Anh", Email = "anh@uit.edu.vn" };
        Eq("22520001", mockUser.DisplayCode, "mock: không có UserCode thì hiển thị Id (chính là mã thẻ)");
        Eq("22520001", new LIBERO.ViewModels.Admin.UserRowViewModel(mockUser, false).Code, "mock: cột \"Mã\" không đổi");

        // Độc giả do Admin tạo (không khai CCCD): màn Tài khoản vẫn hiện mã thẻ và ẩn dòng CCCD.
        var noIdentity = Respond(HttpStatusCode.OK, new UserDto
        {
            UserId = 7, UserCode = "22520099", FullName = "Lê Minh Anh", Email = "anh@uit.edu.vn", IdentityNumber = null,
            Role = ContractRole.Reader, Status = ContractStatus.Active, CreatedAt = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero)
        });
        var (service, session, _) = New(noIdentity);
        var vm = new AccountViewModel(service, new MockLoanService(), session, new RecordingToasts([]));
        Phase7VmTests.WaitFor(() => vm.Email.Length > 0);
        Eq("22520099", vm.UserCode, "màn Tài khoản: tài khoản không có CCCD vẫn hiện mã thẻ");
        Eq(string.Empty, vm.IdentityNumber, "không có CCCD/thẻ SV: chuỗi rỗng");
        Check(!vm.HasIdentityNumber, "không có CCCD/thẻ SV: ẩn dòng tương ứng");
    }

    // ---------- Cờ cấu hình ----------

    private static void FlagSelection()
    {
        Group("FE-101 · Cờ Api:UseUsers bật/tắt");

        var apiBuilt = false;
        var (service, _, _) = New(Respond(HttpStatusCode.OK, Dto()));

        var off = ServiceSelector.Pick<IUserService>("Users", useApi: false, () => new MockUserService(), () =>
        {
            apiBuilt = true;
            return service;
        });
        Check(off is MockUserService && !apiBuilt, "cờ tắt: dùng mock, không dựng adapter API");

        var on = ServiceSelector.Pick<IUserService>("Users", useApi: true, () => new MockUserService(), () => service);
        Check(on is ApiUserService, "cờ bật: dùng ApiUserService");

        var mockProfile = Await(off.UpdateProfileAsync("22520001", "Tên Mock", "0912345678"));
        Check(mockProfile.Success, "tắt cờ: mock cập nhật hồ sơ bình thường, không lỗi, không cần mạng");
    }
}
