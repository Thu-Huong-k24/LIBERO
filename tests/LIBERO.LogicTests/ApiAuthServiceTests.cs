using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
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
/// FE-101: adapter <see cref="ApiAuthService"/>. Kiểm: ánh xạ <c>LoginResponse</c> + <c>GET /me</c> → <c>AuthenticatedUser</c> (id <c>int</c> → <c>string</c>,
/// vai trò, họ tên, email), ghi token, từng loại lỗi (401 INVALID_CREDENTIALS, 403 ACCOUNT_LOCKED, 400 có FieldErrors, 429, 500, mất mạng) → kết quả cho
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
        ProfileFetch();
        Register();
        PasswordResetFlow();
        ForgotPasswordViewModelIntegration();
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

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static UserDto Me(int userId, ContractRole role, string fullName = "Nguyễn Thị Mới", string email = "moi@uit.edu.vn")
        => new()
        {
            UserId = userId,
            UserCode = role == ContractRole.Admin ? "AD0001" : "22520001",
            FullName = fullName,
            Email = email,
            Role = role,
            Status = UserStatus.Active,
            CreatedAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)
        };

    /// <summary>Máy chủ giả: <c>POST /api/auth/login</c> trả <paramref name="login"/>, <c>GET /api/me</c> do <paramref name="me"/> trả lời.</summary>
    private static StubHandler Server(LoginResponse login, Func<HttpRequestMessage, Task<HttpResponseMessage>> me)
        => new(request => request.RequestUri!.AbsolutePath == "/api/me"
            ? me(request)
            : Task.FromResult(JsonResponse(HttpStatusCode.OK, login)));

    /// <summary>Đăng nhập thành công và <c>/me</c> trả hồ sơ khớp token.</summary>
    private static StubHandler LoginStub(int userId, ContractRole role, string fullName = "Nguyễn Thị Mới", string email = "moi@uit.edu.vn")
        => Server(Ok(userId, role), _ => Task.FromResult(JsonResponse(HttpStatusCode.OK, Me(userId, role, fullName, email))));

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
            var (service, tokens, _) = NewService(LoginStub(7, contract));
            var result = Await(service.SignInAsync("a@b.vn", "mk"));

            Check(result.Success && result.User is not null, $"{contract}: đăng nhập thành công có người dùng");
            Eq(ui, result.User?.Role, $"{contract}: vai trò do server quyết định → {ui}");
            Eq("7", result.User?.Id, $"{contract}: id int 7 → string \"7\" (lấy từ claim sub)");
            Check(tokens.Token == JwtFor(7, contract), $"{contract}: token được ghi vào kho trước khi trả kết quả");
        }

        var (byEmail, _, _) = NewService(LoginStub(3, ContractRole.Reader, "Lê Minh Anh", "anh@uit.edu.vn"));
        var email = Await(byEmail.SignInAsync("  anh@uit.edu.vn ", "mk")).User;
        Eq("Lê Minh Anh", email?.FullName, "họ tên lấy từ GET /me, không phải chuỗi người dùng đã nhập");
        Eq("anh@uit.edu.vn", email?.Email, "email lấy từ GET /me");

        var (byCode, _, _) = NewService(LoginStub(4, ContractRole.Librarian, "Nguyễn Thị Lan", "lan@uit.edu.vn"));
        var code = Await(byCode.SignInAsync("NV0007", "mk")).User;
        Eq("Nguyễn Thị Lan", code?.FullName, "đăng nhập bằng mã người dùng vẫn có họ tên thật");
        Eq("lan@uit.edu.vn", code?.Email, "đăng nhập bằng mã người dùng vẫn có email thật (không còn rỗng)");

        var (big, _, _) = NewService(LoginStub(int.MaxValue, ContractRole.Reader));
        Eq("2147483647", Await(big.SignInAsync("a@b.vn", "mk")).User?.Id, "id lớn nhất của int vẫn đúng");
    }

    // ---------- Request gửi đi ----------

    private static void Request()
    {
        Group("FE-101 · Request đăng nhập");

        var stub = LoginStub(1, ContractRole.Reader);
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

        Eq(2, stub.Requests.Count, "đúng hai request: đăng nhập rồi GET /me");
        var profileRequest = stub.Requests[1];
        Eq(HttpMethod.Get, profileRequest.Method, "hồ sơ lấy bằng GET");
        Eq("/api/me", profileRequest.RequestUri?.AbsolutePath, "đúng route CONTRACT_MAPPING #6");
        Eq(tokens.Token, profileRequest.Headers.Authorization?.Parameter, "GET /me mang đúng token vừa nhận");
        Eq("Bearer", profileRequest.Headers.Authorization?.Scheme, "GET /me dùng sơ đồ Bearer");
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

    // ---------- GET /me sau đăng nhập ----------

    private static void ProfileFetch()
    {
        Group("FE-101 · Hồ sơ GET /me sau đăng nhập: lỗi thì không vào ứng dụng với tên sai");

        var login = Ok(5, ContractRole.Reader);

        var (s401, t401, l401) = NewService(Server(login, _ => Task.FromResult(JsonResponse(HttpStatusCode.Unauthorized,
            Error(401, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.")))));
        var r401 = Await(s401.SignInAsync("a@b.vn", "mk"));
        Check(!r401.Success && r401.User is null, "/me 401: đăng nhập thất bại, không có người dùng");
        Check(t401.Token is null, "/me 401: token bị xóa");
        Eq(0, l401.Count, "/me 401 khi chưa có phiên: không toast, không đăng xuất giả");

        var lockedMessage = "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin";
        var (s403, t403, l403) = NewService(Server(login, _ => Task.FromResult(JsonResponse(HttpStatusCode.Forbidden,
            Error(403, lockedMessage, ApiErrorCodes.AccountLocked)))));
        var r403 = Await(s403.SignInAsync("a@b.vn", "mk"));
        Check(!r403.Success && r403.ErrorMessage == lockedMessage, "/me 403 ACCOUNT_LOCKED (khóa ngay sau khi đăng nhập): hiện thông báo khóa");
        Check(t403.Token is null && l403.Count == 0, "/me 403 khóa: token bị xóa, không đăng xuất giả");

        var (s500, t500, _) = NewService(Server(login, _ => Task.FromResult(JsonResponse(HttpStatusCode.InternalServerError, Error(500, "x")))));
        var r500 = Await(s500.SignInAsync("a@b.vn", "mk"));
        Check(!r500.Success && r500.ErrorMessage == ApiFailure.ServerMessage, "/me 500: thông báo chung của máy chủ");
        Check(t500.Token is null, "/me 500: token bị xóa");

        var (sNet, tNet, _) = NewService(Server(login, _ => throw new HttpRequestException("mất mạng")));
        var rNet = Await(sNet.SignInAsync("a@b.vn", "mk"));
        Check(!rNet.Success && rNet.ErrorMessage == ApiFailure.NetworkMessage, "/me mất mạng: thông báo kết nối");
        Check(tNet.Token is null, "/me mất mạng: token bị xóa");

        foreach (var (name, me) in new (string, UserDto)[]
                 {
                     ("userId khác token", Me(6, ContractRole.Reader)),
                     ("vai trò khác LoginResponse", Me(5, ContractRole.Admin)),
                     ("họ tên rỗng", Me(5, ContractRole.Reader, fullName: "  "))
                 })
        {
            var (svc, tokens, _) = NewService(Server(login, _ => Task.FromResult(JsonResponse(HttpStatusCode.OK, me))));
            var result = Await(svc.SignInAsync("a@b.vn", "mk"));
            Check(!result.Success && result.User is null && result.ErrorMessage == ApiAuthService.InvalidResponseMessage, $"/me {name}: thất bại với thông báo chung");
            Check(tokens.Token is null, $"/me {name}: token bị xóa");
        }

        var (sEmpty, tEmpty, _) = NewService(Server(login, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(string.Empty, Encoding.UTF8, "application/json")
        })));
        Check(!Await(sEmpty.SignInAsync("a@b.vn", "mk")).Success && tEmpty.Token is null, "/me thân rỗng: thất bại, token bị xóa");

        // Đăng nhập sai thì không gọi /me (không có token để gọi).
        var wrong = RespondJson(HttpStatusCode.Unauthorized, Error(401, "Tên đăng nhập hoặc mật khẩu không chính xác", ApiErrorCodes.InvalidCredentials));
        var (sWrong, _, _) = NewService(wrong);
        Await(sWrong.SignInAsync("a@b.vn", "sai"));
        Eq(1, wrong.Requests.Count, "đăng nhập sai: chỉ một request, không gọi GET /me");
    }

    // ---------- Đăng ký (BE-102, CONTRACT_MAPPING #2) ----------

    private static UserDto Registered(string code = "22000001")
        => new()
        {
            UserId = 31,
            UserCode = code,
            FullName = "Nguyễn Thị Mới",
            Email = "moi@uit.edu.vn",
            Phone = "0912345678",
            IdentityNumber = "079200000001",
            Role = ContractRole.Reader,
            Status = UserStatus.Active,
            CreatedAt = new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero)
        };

    private static void Register()
    {
        Group("BE-102 · RegisterAsync: POST /api/auth/register");

        var ok = RespondJson(HttpStatusCode.Created, Registered());
        var (service, tokens, log) = NewService(ok);
        var result = Await(service.RegisterAsync(new RegistrationRequest("  Nguyễn Thị Mới ", " moi@uit.edu.vn ", "091 234 5678", " 079200000001 ", " Mat khau 1! ")));

        Check(result.Success && result.User is null, "201: thành công, không có người dùng (đăng ký không đăng nhập)");
        Eq("22000001", result.UserCode, "FE-101 · BR-26: thành công trả mã thẻ máy chủ vừa cấp (UserDto.UserCode)");
        Eq(1, ok.Requests.Count, "đúng một request");
        Eq(HttpMethod.Post, ok.Requests[0].Method, "POST");
        Eq("/api/auth/register", ok.Requests[0].RequestUri!.AbsolutePath, "route /api/auth/register");
        Check(ok.Requests[0].Headers.Authorization is null, "không gửi Bearer (endpoint công khai)");
        Check(tokens.Token is null, "không ghi token sau khi đăng ký");
        Eq(0, log.Count, "không đổi phiên đăng nhập");

        using var doc = JsonDocument.Parse(ok.Bodies[0]);
        var body = doc.RootElement;
        Eq("Nguyễn Thị Mới", body.GetProperty("fullName").GetString(), "FullName được cắt khoảng trắng");
        Eq("moi@uit.edu.vn", body.GetProperty("email").GetString(), "Email được cắt khoảng trắng");
        Eq("0912345678", body.GetProperty("phone").GetString(), "Phone bỏ khoảng trắng bên trong");
        Eq("079200000001", body.GetProperty("identityNumber").GetString(), "IdNumber → IdentityNumber");
        Eq(" Mat khau 1! ", body.GetProperty("password").GetString(), "mật khẩu gửi nguyên văn, không cắt khoảng trắng");
        Check(!body.TryGetProperty("role", out _) && !body.TryGetProperty("userCode", out _) && !body.TryGetProperty("status", out _),
            "request không mang vai trò, mã người dùng hay trạng thái (server quyết định)");

        var noPhone = RespondJson(HttpStatusCode.Created, Registered());
        var (s2, _, _) = NewService(noPhone);
        Await(s2.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "  ", "12345678", "mk12345678")));
        using var doc2 = JsonDocument.Parse(noPhone.Bodies[0]);
        Check(doc2.RootElement.GetProperty("phone").ValueKind == JsonValueKind.Null, "số điện thoại trống → null");

        Group("BE-102 · RegisterAsync: lỗi → thông báo cho form");

        var (dupEmail, _, logEmail) = NewService(RespondJson(HttpStatusCode.Conflict,
            Error(409, "Email này đã được dùng bởi một tài khoản khác.", ApiErrorCodes.DuplicateEmail)));
        var rEmail = Await(dupEmail.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "", "12345678", "mk12345678")));
        Check(!rEmail.Success && rEmail.ErrorMessage == "Email này đã được dùng bởi một tài khoản khác.", "409 DUPLICATE_EMAIL: hiện thông báo của server", rEmail.ErrorMessage);

        var (dupId, _, _) = NewService(RespondJson(HttpStatusCode.Conflict,
            Error(409, "Số CCCD/thẻ sinh viên này đã được đăng ký cho một tài khoản khác.", ApiErrorCodes.DuplicateIdentityNumber)));
        var rId = Await(dupId.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "", "12345678", "mk12345678")));
        Check(!rId.Success && rId.ErrorMessage!.Contains("CCCD"), "409 DUPLICATE_IDENTITY_NUMBER: hiện thông báo của server", rId.ErrorMessage);
        Check(rId.UserCode is null && rEmail.UserCode is null, "409: không có mã thẻ");

        var fields = new Dictionary<string, string[]> { ["Password"] = ["Mật khẩu tối thiểu 8 ký tự."], ["Email"] = ["Email không đúng định dạng."] };
        var (bad, _, logBad) = NewService(RespondJson(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed, fields)));
        var rBad = Await(bad.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "", "12345678", "ngan")));
        Check(!rBad.Success && rBad.ErrorMessage == "Mật khẩu tối thiểu 8 ký tự.", "400: hiện lỗi của trường đầu tiên", rBad.ErrorMessage);
        Eq(0, logBad.Count, "400 có FieldErrors: không toast");

        var (limited, _, _) = NewService(RespondJson((HttpStatusCode)429, Error(429, "Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.")));
        var rLimit = Await(limited.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "", "12345678", "mk12345678")));
        Check(!rLimit.Success && rLimit.ErrorMessage!.Contains("quá nhanh"), "429: báo thao tác quá nhanh", rLimit.ErrorMessage);

        var (s500, _, _) = NewService(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>stack trace bí mật</html>")
        })));
        var r500 = Await(s500.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "", "12345678", "mk12345678")));
        Check(!r500.Success && r500.ErrorMessage == ApiFailure.ServerMessage, "500: thông báo chung, không lộ nội dung máy chủ");

        var (net, _, _) = NewService(Throw(new HttpRequestException("mất mạng")));
        var rNet = Await(net.RegisterAsync(new RegistrationRequest("A", "a@b.vn", "", "12345678", "mk12345678")));
        Check(!rNet.Success && rNet.ErrorMessage == ApiFailure.NetworkMessage, "mất mạng: thông báo kết nối");

        Group("BE-102 · RegisterFormViewModel dùng adapter mà không đổi ViewModel");

        var (formService, _, _) = NewService(RespondJson(HttpStatusCode.Created, Registered()));
        var form = new RegisterFormViewModel(formService);
        string? registeredEmail = null;
        form.Registered += email => registeredEmail = email;
        FillRegisterForm(form);
        form.RegisterCommand.Execute(null);
        V.WaitFor(() => registeredEmail is not null);
        Eq("moi@uit.edu.vn", registeredEmail, "thành công: form báo Registered kèm email");
        Eq("22000001", form.RegisteredUserCode, "FE-101 · BR-26: form giữ mã thẻ vừa cấp để báo cho người dùng");
        Eq("Đăng ký thành công! Mã thẻ thư viện của bạn là 22000001. Vui lòng đăng nhập.",
            RegisterFormViewModel.SuccessMessage(form.RegisteredUserCode), "toast đăng ký nêu rõ mã thẻ, không nhầm với số CCCD/thẻ SV vừa nhập");
        Eq("Đăng ký thành công! Vui lòng đăng nhập.", RegisterFormViewModel.SuccessMessage(null), "không có mã (mock): giữ thông báo cũ");

        var mockForm = new RegisterFormViewModel(new MockAuthService());
        var mockDone = false;
        mockForm.Registered += _ => mockDone = true;
        FillRegisterForm(mockForm);
        mockForm.Email = "mock-moi-" + Guid.NewGuid().ToString("N")[..6] + "@uit.edu.vn";
        mockForm.RegisterCommand.Execute(null);
        V.WaitFor(() => mockDone);
        Check(mockForm.RegisteredUserCode is null, "mock: không có mã thẻ, form không bịa mã");

        var (failService, _, _) = NewService(RespondJson(HttpStatusCode.Conflict,
            Error(409, "Email này đã được dùng bởi một tài khoản khác.", ApiErrorCodes.DuplicateEmail)));
        var failForm = new RegisterFormViewModel(failService);
        string? failedRegistered = null;
        failForm.Registered += email => failedRegistered = email;
        FillRegisterForm(failForm);
        failForm.RegisterCommand.Execute(null);
        V.WaitFor(() => failForm.GeneralError.Length > 0);
        Check(failedRegistered is null, "409: form không báo thành công");
        Check(failForm.RegisteredUserCode is null, "409: form không có mã thẻ");
        Eq("Email này đã được dùng bởi một tài khoản khác.", failForm.GeneralError, "409: GeneralError hiện thông báo của server");
    }

    private static void FillRegisterForm(RegisterFormViewModel form)
    {
        form.FullName = "Nguyễn Thị Mới";
        form.Email = "moi@uit.edu.vn";
        form.Phone = "0912345678";
        form.IdNumber = "079200000001";
        form.Password = "Mat khau 1!";
        form.ConfirmPassword = "Mat khau 1!";
    }

    // ---------- BE-104 · Quên mật khẩu 3 bước (#3, #4, #5) ----------

    private static void PasswordResetFlow()
    {
        Group("BE-104 · Quên mật khẩu (#3 forgot-password, #4 verify-otp, #5 reset-password)");

        var emptyOk = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var (service, _, _) = NewService(emptyOk);

        var r1 = Await(service.RequestPasswordResetAsync("  user@uit.edu.vn "));
        var r2 = Await(service.VerifyOtpAsync(" user@uit.edu.vn ", " 123456 "));
        var r3 = Await(service.ResetPasswordAsync(" user@uit.edu.vn ", " 123456 ", "  MatKhauMoi  "));

        Check(r1.Success && r2.Success && r3.Success, "cả 3 bước thành công với HTTP 200 rỗng");
        Eq(3, emptyOk.Requests.Count, "gọi đúng 3 request HTTP");
        Eq("/api/auth/forgot-password", emptyOk.Requests[0].RequestUri!.AbsolutePath, "route #3");
        Eq("/api/auth/verify-otp", emptyOk.Requests[1].RequestUri!.AbsolutePath, "route #4");
        Eq("/api/auth/reset-password", emptyOk.Requests[2].RequestUri!.AbsolutePath, "route #5");

        using (var d1 = JsonDocument.Parse(emptyOk.Bodies[0]))
            Eq("user@uit.edu.vn", d1.RootElement.GetProperty("email").GetString()!, "#3 cắt khoảng trắng email");
        using (var d2 = JsonDocument.Parse(emptyOk.Bodies[1]))
        {
            Eq("user@uit.edu.vn", d2.RootElement.GetProperty("email").GetString()!, "#4 cắt khoảng trắng email");
            Eq("123456", d2.RootElement.GetProperty("otp").GetString()!, "#4 cắt khoảng trắng otp");
        }
        using (var d3 = JsonDocument.Parse(emptyOk.Bodies[2]))
        {
            Eq("user@uit.edu.vn", d3.RootElement.GetProperty("email").GetString()!, "#5 cắt khoảng trắng email");
            Eq("123456", d3.RootElement.GetProperty("otp").GetString()!, "#5 gửi kèm otp");
            Eq("  MatKhauMoi  ", d3.RootElement.GetProperty("newPassword").GetString()!, "#5 giữ nguyên văn mật khẩu mới");
        }

        // Lỗi 404, 400 INVALID_OTP, 400 VALIDATION_FAILED, 429, mất mạng
        var (notFound, _, _) = NewService(RespondJson(HttpStatusCode.NotFound, Error(404, "Email không tồn tại trong hệ thống.")));
        var nf = Await(notFound.RequestPasswordResetAsync("a@b.vn"));
        Check(!nf.Success && nf.ErrorMessage == "Email không tồn tại trong hệ thống.", "404: giữ nguyên thông báo email không tồn tại");

        var (badOtp, _, _) = NewService(RespondJson(HttpStatusCode.BadRequest,
            Error(400, "Mã OTP không đúng hoặc đã hết hạn.", ApiErrorCodes.InvalidOtp,
                new Dictionary<string, string[]> { ["Otp"] = ["Mã OTP không đúng hoặc đã hết hạn."] })));
        var bo = Await(badOtp.VerifyOtpAsync("a@b.vn", "000000"));
        Check(!bo.Success && bo.ErrorMessage == "Mã OTP không đúng hoặc đã hết hạn.", "400 INVALID_OTP: hiện thông báo OTP sai/hết hạn");

        var (weakPass, _, _) = NewService(RespondJson(HttpStatusCode.BadRequest,
            Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed,
                new Dictionary<string, string[]> { ["NewPassword"] = ["Mật khẩu tối thiểu 8 ký tự."] })));
        var wp = Await(weakPass.ResetPasswordAsync("a@b.vn", "123456", "123"));
        Check(!wp.Success && wp.ErrorMessage == "Mật khẩu tối thiểu 8 ký tự.", "400 VALIDATION_FAILED: ưu tiên thông báo FieldErrors");

        var (rateLimited, _, _) = NewService(RespondJson(HttpStatusCode.TooManyRequests, Error(429, "Quá nhiều yêu cầu.")));
        var rl = Await(rateLimited.VerifyOtpAsync("a@b.vn", "123456"));
        Check(!rl.Success && rl.ErrorMessage is { Length: > 0 }, "429: trả thất bại rõ ràng");

        var (offline, _, _) = NewService(Throw(new HttpRequestException("offline")));
        var off = Await(offline.ResetPasswordAsync("a@b.vn", "123456", "MatKhauMoi@1"));
        Check(!off.Success && off.ErrorMessage == ApiFailure.NetworkMessage, "mất mạng: trả NetworkMessage");
    }

    private static void ForgotPasswordViewModelIntegration()
    {
        Group("BE-104 · ForgotPasswordViewModel nối API & ẩn gợi ý OTP mẫu");

        var savedDemo = AppConfig.IsDemoMode;
        try
        {
            AppConfig.IsDemoMode = true;

            var stub = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
            var (apiAuth, _, _) = NewService(stub);

            var apiVm = new ForgotPasswordViewModel(apiAuth);
            var mockVm = new ForgotPasswordViewModel(new MockAuthService());
            Check(!apiVm.ShowDemoOtpHint, "dùng ApiAuthService (Api:UseAuth=true): ẩn gợi ý mã OTP mẫu");
            Check(mockVm.ShowDemoOtpHint, "dùng MockAuthService: vẫn hiện gợi ý mã OTP mẫu");

            var completed = false;
            apiVm.Completed += () => completed = true;

            // Bước 1 -> Bước 2
            apiVm.Email = "reader@uit.edu.vn";
            apiVm.SendOtpCommand.Execute(null);
            V.WaitFor(() => apiVm.IsStep2);

            // Bước 2 -> Bước 3
            apiVm.Otp = "654321";
            apiVm.VerifyOtpCommand.Execute(null);
            V.WaitFor(() => apiVm.IsStep3);

            // Bước 3 -> Hoàn tất, gửi đúng Email + Otp + NewPassword
            apiVm.NewPassword = "NewPassword@1";
            apiVm.ConfirmPassword = "NewPassword@1";
            apiVm.ResetPasswordCommand.Execute(null);
            V.WaitFor(() => completed);

            Eq(3, stub.Requests.Count, "VM đi trọn 3 bước gọi đủ 3 API");
            using var resetJson = JsonDocument.Parse(stub.Bodies[2]);
            Eq("reader@uit.edu.vn", resetJson.RootElement.GetProperty("email").GetString()!, "reset gửi email đúng");
            Eq("654321", resetJson.RootElement.GetProperty("otp").GetString()!, "reset gửi otp từ bước 2");
            Eq("NewPassword@1", resetJson.RootElement.GetProperty("newPassword").GetString()!, "reset gửi mật khẩu mới");

            // API trả lỗi ở bước 2 -> hiện GeneralError, giữ nguyên ở bước 2
            var (failApi, _, _) = NewService(RespondJson(HttpStatusCode.BadRequest,
                Error(400, "Mã OTP không đúng hoặc đã hết hạn.", ApiErrorCodes.InvalidOtp,
                    new Dictionary<string, string[]> { ["Otp"] = ["Mã OTP không đúng hoặc đã hết hạn."] })));
            var failVm = new ForgotPasswordViewModel(failApi) { Email = "a@b.vn" };
            failVm.GetType(); // giữ tham chiếu
            failVm.SendOtpCommand.Execute(null);
            V.WaitFor(() => failVm.HasGeneralError);
            Eq("Mã OTP không đúng hoặc đã hết hạn.", failVm.GeneralError, "lỗi API hiện vào GeneralError");
            Check(failVm.IsStep1, "bước 1 thất bại không chuyển sang bước 2");
        }
        finally
        {
            AppConfig.IsDemoMode = savedDemo;
        }
    }

    // ---------- Form đăng nhập ----------

    private static void LoginFormIntegration()
    {
        Group("FE-101 · Form đăng nhập dùng adapter mà không đổi ViewModel");

        var (service, _, _) = NewService(LoginStub(12, ContractRole.Admin, "Trần Văn Kiên", "kien@uit.edu.vn"));
        var form = new LoginFormViewModel(service);
        AuthenticatedUser? signedIn = null;
        form.SignedIn += user => signedIn = user;
        form.UserName = "AD0001";
        form.Password = "Mat khau 1!";
        form.SignInCommand.Execute(null);
        V.WaitFor(() => signedIn is not null);
        Check(signedIn is { Id: "12", Role: UiRole.Admin, FullName: "Trần Văn Kiên", Email: "kien@uit.edu.vn" },
            "đăng nhập thành công phát SignedIn với id, vai trò, họ tên và email từ API", signedIn?.ToString());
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
