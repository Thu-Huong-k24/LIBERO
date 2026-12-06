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
        AdminMethodsNotConnected();
        AccountViewModelIntegration();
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

    private static void AdminMethodsNotConnected()
    {
        Group("FE-101 · Thao tác quản trị người dùng chưa có endpoint (BE-105) trả thất bại rõ ràng");

        var stub = Respond(HttpStatusCode.OK, Dto());
        var (service, _, _) = New(stub);
        var draft = new UserDraft("Tên", "a@b.vn", UiRole.Reader, "0912345678", "MatKhau12345", false);

        var failures = new ServiceResult[]
        {
            Await(service.GetUsersAsync(new UserQuery())),
            Await(service.GetSummaryAsync()),
            Await(service.CreateAsync(draft)),
            Await(service.UpdateAsync("7", draft)),
            Await(service.LockAsync("7", "lý do")),
            Await(service.UnlockAsync("7"))
        };

        Check(failures.All(r => !r.Success && r.Message == ApiUserService.AdminNotConnectedMessage),
            "danh sách/tạo/sửa/khóa/mở khóa: thất bại kèm hướng dẫn tắt cờ, không giả thành công");
        Eq(0, stub.Requests.Count, "không gọi API cho các phương thức chưa có endpoint");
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
        Eq("7", vm.UserId, "mã người dùng hiển thị là id số của API (giới hạn đã biết: chưa là mã thẻ)");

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
