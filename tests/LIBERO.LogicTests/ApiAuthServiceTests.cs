using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Auth;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using UiRole = LIBERO.Models.UserRole;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-101 (phần 1): adapter <see cref="ApiAuthService"/>. Kiểm: ánh xạ <c>LoginResponse</c> → <c>AuthenticatedUser</c> (id <c>int</c> → <c>string</c>,
/// vai trò), ghi token, từng loại lỗi (401 INVALID_CREDENTIALS, 403 ACCOUNT_LOCKED, 400 có FieldErrors, 429, 500, mất mạng) → kết quả cho
/// form đăng nhập, phản hồi hỏng, cờ <c>Api:UseAuth</c> bật/tắt. Chỉ dùng máy chủ giả; không kiểm XAML hay cửa sổ.
/// </summary>
public static class ApiAuthServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        Mapping();
        Request();
        NullInput();
        Failures();
        HandlerDoesNotLogOutAtLogin();
        MalformedResponses();
        NotConnectedMethods();
        LoginFormIntegration();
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

    private static StubHandler Respond(HttpStatusCode status, string body)
        => new(_ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") }));

    private static StubHandler RespondJson(HttpStatusCode status, object body) => Respond(status, JsonSerializer.Serialize(body, Web));

    private static StubHandler Throw(Exception ex) => new(_ => throw ex);

    private static string Base64Url(string text)
        => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>JWT giả đúng hình dạng của API (header.payload.signature); chữ ký không được client kiểm nên để tùy ý.</summary>
    private static string Jwt(string payloadJson) => $"{Base64Url("{\"alg\":\"HS256\",\"typ\":\"JWT\"}")}.{Base64Url(payloadJson)}.c2ln";

    private static string JwtFor(int userId, ContractRole role)
        => Jwt($"{{\"sub\":\"{userId}\",\"role\":\"{role}\",\"jti\":\"abc\"}}");

    private static LoginResponse Ok(int userId, ContractRole role)
        => new() { AccessToken = JwtFor(userId, role), Role = role };

    private static ApiError Error(int status, string message, string? code = null, Dictionary<string, string[]>? fields = null)
        => new() { Status = status, Message = message, Code = code, FieldErrors = fields };

    private static (ApiAuthService Service, InMemoryTokenStore Tokens, List<string> Log) NewService(StubHandler stub, bool signedIn = false)
    {
        var log = new List<string>();
        var tokens = new InMemoryTokenStore();
        var session = new DemoSessionContext();
        if (signedIn)
            session.SignIn(new AuthenticatedUser("9", "Đã đăng nhập", "x@y.z", UiRole.Reader));
        session.SessionChanged += (_, _) => log.Add(session.IsSignedIn ? "signed-in" : "signed-out");

        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = Base.ToString() }, tokens, new UiApiFailureHandler(session, new RecordingToasts(log), tokens), stub);
        return (new ApiAuthService(client, tokens), tokens, log);
    }

    // ---------- Ánh xạ thành công ----------

    private static void Mapping()
    {
        Group("FE-101 · Đăng nhập thành công: ánh xạ LoginResponse → AuthenticatedUser");

        foreach (var (contract, ui) in new[]
                 {
                     (ContractRole.Reader, UiRole.Reader), (ContractRole.Librarian, UiRole.Librarian), (ContractRole.Admin, UiRole.Admin)
                 })
        {
            var (service, tokens, _) = NewService(RespondJson(HttpStatusCode.OK, Ok(7, contract)));
            var result = Await(service.SignInAsync("a@b.vn", "mk"));

            Check(result.Success && result.User is not null, $"{contract}: đăng nhập thành công có người dùng");
            Eq(ui, result.User?.Role, $"{contract}: vai trò do server quyết định → {ui}");
            Eq("7", result.User?.Id, $"{contract}: id int 7 → string \"7\" (lấy từ claim sub)");
            Check(tokens.Token == JwtFor(7, contract), $"{contract}: token được ghi vào kho trước khi trả kết quả");
        }

        var (byEmail, _, _) = NewService(RespondJson(HttpStatusCode.OK, Ok(3, ContractRole.Reader)));
        var email = Await(byEmail.SignInAsync("  anh@uit.edu.vn ", "mk")).User;
        Eq("anh@uit.edu.vn", email?.Email, "định danh là email → Email, đã cắt khoảng trắng");
        Eq("anh@uit.edu.vn", email?.FullName, "tên hiển thị tạm là chuỗi đã nhập (chờ GET /me, BE-103)");

        var (byCode, _, _) = NewService(RespondJson(HttpStatusCode.OK, Ok(4, ContractRole.Librarian)));
        var code = Await(byCode.SignInAsync("NV0007", "mk")).User;
        Eq(string.Empty, code?.Email, "định danh là mã người dùng → không bịa email");
        Eq("NV0007", code?.FullName, "định danh là mã người dùng → tên hiển thị tạm là mã");

        var (big, _, _) = NewService(RespondJson(HttpStatusCode.OK, Ok(int.MaxValue, ContractRole.Reader)));
        Eq("2147483647", Await(big.SignInAsync("a@b.vn", "mk")).User?.Id, "id lớn nhất của int vẫn đúng");
    }

    // ---------- Request gửi đi ----------

    private static void Request()
    {
        Group("FE-101 · Request đăng nhập");

        var stub = RespondJson(HttpStatusCode.OK, Ok(1, ContractRole.Reader));
        var (service, tokens, _) = NewService(stub);
        tokens.Set("token-cu-con-sot-lai");

        Await(service.SignInAsync("  a@b.vn ", "Mat khau 1!"));

        var request = stub.Requests[0];
        Eq(HttpMethod.Post, request.Method, "dùng POST");
        Eq("/api/auth/login", request.RequestUri?.AbsolutePath, "đúng route CONTRACT_MAPPING #1");
        Check(request.Headers.Authorization is null, "không gửi token cũ còn sót lại kèm yêu cầu đăng nhập");

        using var body = JsonDocument.Parse(stub.Bodies[0]);
        var names = body.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Check(names.SequenceEqual(["identifier", "password"]), "thân JSON camelCase chỉ có identifier và password", string.Join(",", names));
        Eq("a@b.vn", body.RootElement.GetProperty("identifier").GetString(), "identifier đã cắt khoảng trắng");
        Eq("Mat khau 1!", body.RootElement.GetProperty("password").GetString(), "mật khẩu giữ nguyên, không cắt khoảng trắng");
        Check(tokens.Token != "token-cu-con-sot-lai", "token cũ được thay bằng token mới");
    }

    // ---------- Đầu vào null ----------

    private static void NullInput()
    {
        Group("FE-101 · Caller truyền userName null");

        var stub = RespondJson(HttpStatusCode.BadRequest,
            Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed,
                new Dictionary<string, string[]> { ["Identifier"] = ["Nhập email hoặc mã người dùng."] }));
        var (service, tokens, _) = NewService(stub);

        AuthResult? result = null;
        Exception? thrown = null;
        try
        {
            result = Await(service.SignInAsync(null!, "mk"));
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        Check(thrown is null, "userName null không ném NullReferenceException", thrown?.GetType().Name);
        Check(result is { Success: false }, "userName null: thất bại theo thông báo của server");
        using var body = JsonDocument.Parse(stub.Bodies[0]);
        Eq(string.Empty, body.RootElement.GetProperty("identifier").GetString(), "userName null được gửi như chuỗi rỗng để server báo 400 theo trường");
        Check(tokens.Token is null, "không có token");
    }

    // ---------- Lỗi ----------

    private static void Failures()
    {
        Group("FE-101 · Lỗi → kết quả cho form đăng nhập");

        var invalid = RespondJson(HttpStatusCode.Unauthorized,
            Error(401, "Tên đăng nhập hoặc mật khẩu không chính xác", ApiErrorCodes.InvalidCredentials));
        var (s1, t1, log1) = NewService(invalid);
        var r1 = Await(s1.SignInAsync("a@b.vn", "sai"));
        Check(!r1.Success && r1.User is null, "401 INVALID_CREDENTIALS: thất bại, không có người dùng");
        Eq("Tên đăng nhập hoặc mật khẩu không chính xác", r1.ErrorMessage, "hiện đúng thông báo của server");
        Check(t1.Token is null, "thất bại thì không có token");
        Eq(0, log1.Count, "401 lúc đăng nhập: không toast, không đăng xuất giả (form tự hiện lỗi)");

        var locked = RespondJson(HttpStatusCode.Forbidden,
            Error(403, "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin", ApiErrorCodes.AccountLocked));
        var (s2, t2, log2) = NewService(locked);
        var r2 = Await(s2.SignInAsync("a@b.vn", "mk"));
        Check(!r2.Success, "403 ACCOUNT_LOCKED: thất bại");
        Eq("Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin", r2.ErrorMessage, "hiện thông báo khóa theo BR-29");
        Check(t2.Token is null && log2.Count == 0, "ACCOUNT_LOCKED lúc đăng nhập: không token, không toast, không đăng xuất");

        var fields = new Dictionary<string, string[]> { ["Password"] = ["Nhập mật khẩu."], ["Identifier"] = ["Nhập email hoặc mã người dùng."] };
        var (s3, _, _) = NewService(RespondJson(HttpStatusCode.BadRequest,
            Error(400, "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại các trường nhập liệu.", ApiErrorCodes.ValidationFailed, fields)));
        var r3 = Await(s3.SignInAsync("a@b.vn", "mk"));
        Check(!r3.Success && r3.ErrorMessage is "Nhập mật khẩu." or "Nhập email hoặc mã người dùng.", "400 có FieldErrors: hiện thông báo của một trường cụ thể", r3.ErrorMessage);

        var (s3b, _, _) = NewService(RespondJson(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.")));
        Eq("Dữ liệu không hợp lệ.", Await(s3b.SignInAsync("a@b.vn", "mk")).ErrorMessage, "400 không có trường nào: dùng thông báo chung");

        var (s4, _, _) = NewService(RespondJson((HttpStatusCode)429, Error(429, "Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.")));
        var r4 = Await(s4.SignInAsync("a@b.vn", "mk"));
        Check(!r4.Success && r4.ErrorMessage == "Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.", "429: hiện thông báo của server");

        var (s5, t5, _) = NewService(Respond(HttpStatusCode.InternalServerError, "<html>stack trace bí mật</html>"));
        var r5 = Await(s5.SignInAsync("a@b.vn", "mk"));
        Eq(ApiFailure.ServerMessage, r5.ErrorMessage, "500: thông báo chung, không lộ nội dung máy chủ");
        Check(t5.Token is null, "500: không có token");

        var (s6, t6, _) = NewService(Throw(new HttpRequestException("connection refused")));
        var r6 = Await(s6.SignInAsync("a@b.vn", "mk"));
        Check(!r6.Success && r6.ErrorMessage == ApiFailure.NetworkMessage, "mất mạng: thông báo kết nối");
        Check(t6.Token is null, "mất mạng: không có token");

        var (s7, _, _) = NewService(Throw(new TaskCanceledException("timeout")));
        Eq(ApiFailure.TimeoutMessage, Await(s7.SignInAsync("a@b.vn", "mk")).ErrorMessage, "quá thời gian chờ: thông báo timeout");
    }

    private static void HandlerDoesNotLogOutAtLogin()
    {
        Group("FE-101 · Lỗi lúc đăng nhập không đụng tới phiên khác");

        // Chưa đăng nhập: 401/403 là lỗi của chính màn đăng nhập. (Trường hợp đang đăng nhập đã được FE-001 kiểm ở UiHandler.)
        var (service, _, log) = NewService(RespondJson(HttpStatusCode.Unauthorized,
            Error(401, "Tên đăng nhập hoặc mật khẩu không chính xác", ApiErrorCodes.InvalidCredentials)), signedIn: false);
        Await(service.SignInAsync("a@b.vn", "sai"));
        Await(service.SignInAsync("a@b.vn", "sai"));
        Check(log.Count == 0, "đăng nhập sai nhiều lần: không có toast hay sự kiện phiên");
    }

    // ---------- Phản hồi hỏng ----------

    private static void MalformedResponses()
    {
        Group("FE-101 · Phản hồi đăng nhập hỏng không tạo phiên");

        foreach (var (name, token) in new[]
                 {
                     ("token không phải JWT", "khong-phai-jwt"),
                     ("payload không phải base64", "a.@@@.c"),
                     ("payload không phải JSON", $"a.{Base64Url("khong phai json")}.c"),
                     ("thiếu claim sub", Jwt("{\"role\":\"Reader\"}")),
                     ("sub không phải số", Jwt("{\"sub\":\"abc\"}")),
                     ("sub bằng 0", Jwt("{\"sub\":\"0\"}")),
                     ("sub âm", Jwt("{\"sub\":\"-5\"}")),
                     ("sub vượt int", Jwt("{\"sub\":\"2147483648\"}")),
                     ("payload là mảng", Jwt("[1,2]"))
                 })
        {
            var (service, tokens, _) = NewService(RespondJson(HttpStatusCode.OK, new LoginResponse { AccessToken = token, Role = ContractRole.Reader }));
            var result = Await(service.SignInAsync("a@b.vn", "mk"));
            Check(!result.Success && result.User is null && result.ErrorMessage == ApiAuthService.InvalidResponseMessage, $"{name}: thất bại với thông báo chung");
            Check(tokens.Token is null, $"{name}: không lưu token");
        }

        var (blank, blankTokens, _) = NewService(Respond(HttpStatusCode.OK, "{\"accessToken\":\"  \",\"role\":\"Reader\"}"));
        Check(!Await(blank.SignInAsync("a@b.vn", "mk")).Success && blankTokens.Token is null, "AccessToken rỗng: thất bại, không lưu token");

        var (badRole, badRoleTokens, _) = NewService(Respond(HttpStatusCode.OK, $"{{\"accessToken\":\"{JwtFor(1, ContractRole.Reader)}\",\"role\":\"Hacker\"}}"));
        var badRoleResult = Await(badRole.SignInAsync("a@b.vn", "mk"));
        Check(!badRoleResult.Success && badRoleTokens.Token is null, "vai trò lạ: thất bại, không lưu token (không đoán vai trò)");

        var (empty, emptyTokens, _) = NewService(Respond(HttpStatusCode.OK, string.Empty));
        Check(!Await(empty.SignInAsync("a@b.vn", "mk")).Success && emptyTokens.Token is null, "thân rỗng: thất bại, không lưu token");
    }

    // ---------- Phương thức chưa nối ----------

    private static void NotConnectedMethods()
    {
        Group("FE-101 · Phương thức chưa có endpoint trả thất bại rõ ràng");

        var stub = RespondJson(HttpStatusCode.OK, Ok(1, ContractRole.Reader));
        var (service, _, _) = NewService(stub);

        var results = new[]
        {
            Await(service.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "0900000000", "12345678", "mk12345678"))),
            Await(service.RequestPasswordResetAsync("a@b.vn")),
            Await(service.VerifyOtpAsync("a@b.vn", "123456")),
            Await(service.ResetPasswordAsync("a@b.vn", "mk12345678"))
        };

        Check(results.All(r => !r.Success && r.ErrorMessage == ApiAuthService.NotConnectedMessage),
            "đăng ký/OTP/đặt lại mật khẩu: thất bại kèm hướng dẫn tắt cờ, không giả thành công");
        Eq(0, stub.Requests.Count, "không gọi API cho các phương thức chưa có endpoint");
    }

    // ---------- Form đăng nhập ----------

    private static void LoginFormIntegration()
    {
        Group("FE-101 · Form đăng nhập dùng adapter mà không đổi ViewModel");

        var (service, _, _) = NewService(RespondJson(HttpStatusCode.OK, Ok(12, ContractRole.Admin)));
        var form = new LoginFormViewModel(service);
        AuthenticatedUser? signedIn = null;
        form.SignedIn += user => signedIn = user;
        form.UserName = "AD0001";
        form.Password = "Mat khau 1!";
        form.SignInCommand.Execute(null);
        V.WaitFor(() => signedIn is not null);
        Check(signedIn is { Id: "12", Role: UiRole.Admin }, "đăng nhập thành công phát SignedIn với id và vai trò từ API", signedIn?.ToString());
        Eq(string.Empty, form.GeneralError, "không có lỗi chung khi thành công");

        var (bad, _, _) = NewService(RespondJson(HttpStatusCode.Unauthorized,
            Error(401, "Tên đăng nhập hoặc mật khẩu không chính xác", ApiErrorCodes.InvalidCredentials)));
        var badForm = new LoginFormViewModel(bad) { UserName = "a@b.vn", Password = "sai" };
        AuthenticatedUser? leaked = null;
        badForm.SignedIn += user => leaked = user;
        badForm.SignInCommand.Execute(null);
        V.WaitFor(() => badForm.HasGeneralError);
        Check(leaked is null, "sai mật khẩu: không phát SignedIn");
        Eq("Tên đăng nhập hoặc mật khẩu không chính xác", badForm.GeneralError, "form hiện thông báo của server");
    }

    // ---------- Cờ cấu hình ----------

    private static void FlagSelection()
    {
        Group("FE-101 · Cờ Api:UseAuth bật/tắt");

        var apiBuilt = false;
        var (service, _, _) = NewService(RespondJson(HttpStatusCode.OK, Ok(1, ContractRole.Reader)));

        var off = ServiceSelector.Pick<IAuthService>("Auth", useApi: false, () => new MockAuthService(), () =>
        {
            apiBuilt = true;
            return service;
        });
        Check(off is MockAuthService && !apiBuilt, "cờ tắt: dùng mock, không dựng adapter API");

        var on = ServiceSelector.Pick<IAuthService>("Auth", useApi: true, () => new MockAuthService(), () => service);
        Check(on is ApiAuthService, "cờ bật: dùng ApiAuthService");

        // Tắt cờ thì đăng nhập mock vẫn chạy như trước (không lỗi, không cần mạng).
        var demo = Await(off.SignInAsync("anh.lm@student.uit.edu.vn", "123456"));
        Check(demo.Success || demo.ErrorMessage is not null, "tắt cờ: mock trả kết quả bình thường, không ném lỗi");
    }
}
