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
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-001: nền tích hợp WPF ↔ API. Kiểm: gắn Bearer, ánh xạ từng loại lỗi (CLAUDE.md §5), xử lý lỗi dùng chung của giao diện,
/// quy ước id int ↔ string, cờ <c>Api:*</c> và bộ chọn mock/API. Chỉ dùng máy chủ giả (không mạng), và không kiểm XAML/cửa sổ.
/// </summary>
public static class ApiFoundationTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static readonly string[] AllFlags =
        ["UseAuth", "UseCatalog", "UseBooks", "UseReservations", "UseLoans", "UseUsers", "UseConfig", "UseReports", "UseNotifications"];

    public static void RunAll()
    {
        BearerHeader();
        RequestsAndResponses();
        ErrorMapping();
        TransportErrors();
        UiHandler();
        TokenLifetime();
        ServiceResultMapping();
        Ids();
        Options();
        Selector();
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

    private static StubHandler Respond(HttpStatusCode status, string? body = null, string contentType = "application/json")
        => new(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = body is null ? new StringContent(string.Empty) : new StringContent(body, Encoding.UTF8, contentType)
        }));

    private static StubHandler RespondJson(HttpStatusCode status, object body)
        => Respond(status, JsonSerializer.Serialize(body, Web));

    private sealed class RecordingFailureHandler : IApiFailureHandler
    {
        public List<ApiFailure> Failures { get; } = [];
        public void Handle(ApiFailure failure) => Failures.Add(failure);
    }

    private static (ApiClient Client, ITokenStore Tokens, RecordingFailureHandler Failures) NewClient(StubHandler stub)
    {
        var tokens = new InMemoryTokenStore();
        var failures = new RecordingFailureHandler();
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, tokens, failures, stub);
        return (client, tokens, failures);
    }

    private static ApiFailure Failure<TV>(ApiResult<TV> result) => result.Failure!;

    private static ApiError Error(int status, string message, string? code = null, Dictionary<string, string[]>? fields = null)
        => new() { Status = status, Message = message, Code = code, FieldErrors = fields };

    // ---------- Gắn Bearer ----------

    private static void BearerHeader()
    {
        Group("FE-001 · Gắn Bearer token");

        var stub = Respond(HttpStatusCode.OK, "{}");
        var (client, tokens, _) = NewClient(stub);

        Await(client.GetAsync<JsonElement>("api/me"));
        Check(stub.Requests[0].Headers.Authorization is null, "chưa có token thì không gửi Authorization");

        tokens.Set("token-1");
        Await(client.GetAsync<JsonElement>("api/me"));
        Eq("Bearer", stub.Requests[1].Headers.Authorization?.Scheme, "có token thì gửi scheme Bearer");
        Eq("token-1", stub.Requests[1].Headers.Authorization?.Parameter, "đúng giá trị token");

        tokens.Set("token-2");
        Await(client.GetAsync<JsonElement>("api/me"));
        Eq("token-2", stub.Requests[2].Headers.Authorization?.Parameter, "đổi token thì request kế tiếp dùng token mới");

        tokens.Clear();
        Await(client.GetAsync<JsonElement>("api/me"));
        Check(stub.Requests[3].Headers.Authorization is null, "xóa token thì không gửi nữa");

        tokens.Set("secret-token");
        Await(client.GetAsync<JsonElement>("http://evil.example.com/steal"));
        Check(stub.Requests[4].Headers.Authorization is null, "URL tuyệt đối tới máy chủ khác không nhận token (không lộ token)");
        Await(client.GetAsync<JsonElement>("http://localhost:9999/api/me"));
        Check(stub.Requests[5].Headers.Authorization is null, "cùng host khác cổng cũng không nhận token");
        Await(client.GetAsync<JsonElement>("http://localhost:5080/api/me"));
        Eq("secret-token", stub.Requests[6].Headers.Authorization?.Parameter, "URL tuyệt đối tới đúng máy chủ API vẫn nhận token");

        var explicitRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(Base, "api/me"));
        explicitRequest.Headers.Authorization = new("Basic", "abc");
        using var invoker = new HttpMessageInvoker(new BearerTokenHandler(tokens, Base, stub));
        Await(invoker.SendAsync(explicitRequest, CancellationToken.None));
        Eq("Basic", stub.Requests[^1].Headers.Authorization?.Scheme, "không ghi đè Authorization đã đặt sẵn");

        try
        {
            tokens.Set(" ");
            Check(false, "Set token rỗng phải bị từ chối");
        }
        catch (ArgumentException)
        {
            Check(true, "Set token rỗng/khoảng trắng bị từ chối");
        }
    }

    // ---------- Gửi và nhận ----------

    private static void RequestsAndResponses()
    {
        Group("FE-001 · ApiClient: gửi DTO và đọc kết quả");

        var response = new LoginResponse { AccessToken = "jwt.abc", Role = ContractRole.Librarian };
        var stub = RespondJson(HttpStatusCode.OK, response);
        var (client, _, failures) = NewClient(stub);

        var result = Await(client.PostAsync<LoginResponse>("api/auth/login", new LoginRequest { Identifier = "a@b.c", Password = "Secret123" }));

        Check(result.IsSuccess, "đăng nhập thành công");
        Eq("jwt.abc", result.Value!.AccessToken, "đọc đúng AccessToken");
        Eq(ContractRole.Librarian, result.Value.Role, "enum đọc từ chuỗi PascalCase");
        Eq(HttpMethod.Post, stub.Requests[0].Method, "dùng POST");
        Eq("http://localhost:5080/api/auth/login", stub.Requests[0].RequestUri?.ToString(), "ghép đúng BaseAddress + đường dẫn tương đối");
        Eq("application/json", stub.Requests[0].Content?.Headers.ContentType?.MediaType, "gửi JSON");
        using (var sent = JsonDocument.Parse(stub.Bodies[0]))
        {
            Check(sent.RootElement.TryGetProperty("identifier", out _) && sent.RootElement.TryGetProperty("password", out _),
                "thân gửi lên dùng camelCase");
        }

        Eq(0, failures.Failures.Count, "thành công không gọi bộ xử lý lỗi");

        var user = new UserDto
        {
            UserId = 5, UserCode = "RD0005", FullName = "Nguyễn Văn A", Email = "a@b.c", Role = ContractRole.Reader,
            Status = UserStatus.Locked, CreatedAt = new DateTimeOffset(2026, 12, 7, 1, 0, 0, TimeSpan.Zero)
        };
        var (client2, _, _) = NewClient(RespondJson(HttpStatusCode.OK, user));
        var got = Await(client2.GetAsync<UserDto>("api/me")).Value!;
        Check(got.UserId == 5 && got.Status == UserStatus.Locked && got.FullName == "Nguyễn Văn A", "đọc UserDto đầy đủ, giữ tiếng Việt có dấu");
        Eq(TimeSpan.Zero, got.CreatedAt.Offset, "thời gian UTC giữ offset +00:00 (D-19)");

        var (client3, _, _) = NewClient(Respond(HttpStatusCode.NoContent));
        Check(Await(client3.PutAsync("api/books/1/cover", null)).IsSuccess, "PUT trả 204 không thân là thành công");
        Check(Await(client3.DeleteAsync("api/reservations/1/cancel")).IsSuccess, "DELETE không thân là thành công");

        var (client4, _, _) = NewClient(Respond(HttpStatusCode.OK, "{ không phải json"));
        Eq(ApiFailureKind.Unexpected, Await(client4.GetAsync<UserDto>("api/me")).Failure?.Kind, "thân 200 hỏng → Unexpected, không ném ngoại lệ");

        var (client5, _, _) = NewClient(Respond(HttpStatusCode.OK));
        Eq(ApiFailureKind.Unexpected, Await(client5.GetAsync<UserDto>("api/me")).Failure?.Kind, "thân 200 rỗng nhưng cần giá trị → Unexpected");
    }

    // ---------- Ánh xạ lỗi ----------

    private static void ErrorMapping()
    {
        Group("FE-001 · Ánh xạ ApiError → ApiFailure (CLAUDE.md §5)");

        ApiFailure Run(HttpStatusCode status, ApiError error)
        {
            var (client, _, _) = NewClient(RespondJson(status, error));
            return Failure(Await(client.GetAsync<UserDto>("api/x")));
        }

        var unauthorized = Run(HttpStatusCode.Unauthorized, Error(401, "Phiên hết hạn."));
        Check(unauthorized.Kind == ApiFailureKind.Unauthorized && unauthorized.Status == 401 && unauthorized.Message == "Phiên hết hạn.",
            "401 → Unauthorized, giữ thông báo của server");

        var locked = Run(HttpStatusCode.Forbidden, Error(403, "Tài khoản đã bị khóa.", ApiErrorCodes.AccountLocked));
        Check(locked.Kind == ApiFailureKind.AccountLocked && locked.Code == ApiErrorCodes.AccountLocked, "403 + ACCOUNT_LOCKED → AccountLocked");

        Eq(ApiFailureKind.Forbidden, Run(HttpStatusCode.Forbidden, Error(403, "Bạn không có quyền.")).Kind, "403 khác → Forbidden");

        var fields = new Dictionary<string, string[]> { ["Email"] = ["Email không hợp lệ."], ["Items[0].BookCopyId"] = ["Bắt buộc."] };
        var validation = Run(HttpStatusCode.BadRequest, Error(400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed, fields));
        Eq(ApiFailureKind.Validation, validation.Kind, "400 → Validation");
        Eq("Email không hợp lệ.", validation.FieldErrors?["Email"][0], "giữ FieldErrors theo tên trường PascalCase");
        Check(validation.FieldErrors?.ContainsKey("Items[0].BookCopyId") == true, "khóa FieldErrors dạng Items[0].X được giữ nguyên");

        Eq(ApiFailureKind.NotFound, Run(HttpStatusCode.NotFound, Error(404, "Không tìm thấy sách.")).Kind, "404 → NotFound");

        var conflict = Run(HttpStatusCode.Conflict, Error(409, "Độc giả đã vượt hạn mức.", ApiErrorCodes.LoanLimitExceeded));
        Check(conflict.Kind == ApiFailureKind.Conflict && conflict.Code == ApiErrorCodes.LoanLimitExceeded, "409 → Conflict kèm Code");

        var server = Run(HttpStatusCode.InternalServerError, Error(500, "Chi tiết nội bộ: Password=hunter2"));
        Check(server.Kind == ApiFailureKind.Server && !server.Message.Contains("hunter2") && server.Message == ApiFailure.ServerMessage,
            "5xx → Server, chỉ dùng thông báo chung (không hiện nội dung máy chủ gửi)");

        Eq(ApiFailureKind.Server, Run(HttpStatusCode.BadGateway, Error(502, "Không gửi được email.", ApiErrorCodes.SmtpTestFailed)).Kind, "502 → Server");

        var (htmlClient, _, _) = NewClient(Respond(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"));
        var html = Failure(Await(htmlClient.GetAsync<UserDto>("api/x")));
        Check(html.Kind == ApiFailureKind.Server && html.Message == ApiFailure.ServerMessage, "trang lỗi HTML của proxy → Server, thông báo chung");

        var (emptyClient, _, _) = NewClient(Respond(HttpStatusCode.NotFound));
        var empty = Failure(Await(emptyClient.GetAsync<UserDto>("api/x")));
        Check(empty.Kind == ApiFailureKind.NotFound && !string.IsNullOrWhiteSpace(empty.Message), "404 thân rỗng vẫn có thông báo mặc định tiếng Việt");

        var (emptyLocked, _, _) = NewClient(Respond(HttpStatusCode.Forbidden));
        Eq(ApiFailureKind.Forbidden, Failure(Await(emptyLocked.GetAsync<UserDto>("api/x"))).Kind, "403 thân rỗng (không biết mã) → Forbidden, không phải AccountLocked");

        Eq(ApiFailureKind.Unexpected, Run(HttpStatusCode.MethodNotAllowed, Error(405, "Phương thức không được hỗ trợ.")).Kind, "mã 4xx lạ → Unexpected");

        var (hc, _, failures) = NewClient(RespondJson(HttpStatusCode.Conflict, Error(409, "x", ApiErrorCodes.BookUnavailable)));
        Await(hc.GetAsync<UserDto>("api/x"));
        Await(hc.GetAsync<UserDto>("api/x"));
        Eq(2, failures.Failures.Count, "bộ xử lý lỗi được gọi đúng một lần cho mỗi lỗi");
    }

    private static void TransportErrors()
    {
        Group("FE-001 · Lỗi mạng, quá hạn, hủy");

        var (client, _, failures) = NewClient(new StubHandler(_ => throw new HttpRequestException("connection refused")));
        var network = Failure(Await(client.GetAsync<UserDto>("api/x")));
        Check(network.Kind == ApiFailureKind.Network && network.Status == 0 && network.Message == ApiFailure.NetworkMessage, "mất mạng → Network (không ném ngoại lệ)");
        Eq(1, failures.Failures.Count, "lỗi mạng cũng qua bộ xử lý chung");

        var (client2, _, _) = NewClient(new StubHandler(_ => throw new TaskCanceledException("timeout")));
        var timeout = Failure(Await(client2.GetAsync<UserDto>("api/x")));
        Check(timeout.Kind == ApiFailureKind.Network && timeout.Message == ApiFailure.TimeoutMessage, "quá thời gian chờ → Network với thông báo riêng");

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var (client3, _, failures3) = NewClient(new StubHandler(_ => throw new TaskCanceledException()));
        var threw = false;
        try
        {
            Await(client3.GetAsync<UserDto>("api/x", cts.Token));
        }
        catch (OperationCanceledException)
        {
            threw = true;
        }

        Check(threw, "người dùng chủ động hủy thì ném OperationCanceledException (không phải lỗi mạng)");
        Eq(0, failures3.Failures.Count, "hủy chủ động không gọi bộ xử lý lỗi");

        // Review H1: 2xx mà thân là trang HTML (proxy/captive portal) không được ném ngoại lệ ra khỏi ApiClient,
        // vì ngoại lệ sẽ văng lên dispatcher của WPF thay vì thành ApiFailure. (Đã kiểm: trên .NET 8 đây là JsonException
        // nên vốn đã được bắt; test giữ lại để khóa hành vi.)
        var (htmlOk, _, htmlOkFailures) = NewClient(Respond(HttpStatusCode.OK, "<html>Login to Wi-Fi</html>", "text/html"));
        ApiResult<UserDto>? htmlOkResult = null;
        Exception? htmlOkThrown = null;
        try { htmlOkResult = Await(htmlOk.GetAsync<UserDto>("api/x")); }
        catch (Exception ex) { htmlOkThrown = ex; }
        Check(htmlOkThrown is null, "200 text/html không ném ngoại lệ ra khỏi ApiClient" + (htmlOkThrown is null ? "" : $" (ném {htmlOkThrown.GetType().Name})"));
        Check(htmlOkResult is { IsSuccess: false } && Failure(htmlOkResult).Kind == ApiFailureKind.Unexpected
            && Failure(htmlOkResult).Message == ApiFailure.UnexpectedMessage, "200 text/html → Unexpected, thông báo chung");
        Eq(1, htmlOkFailures.Failures.Count, "200 text/html cũng qua bộ xử lý lỗi chung");

        var (ioClient, _, ioFailures) = NewClient(new StubHandler(_ => throw new System.IO.IOException("connection reset")));
        ApiResult<UserDto>? ioResult = null;
        Exception? ioThrown = null;
        try { ioResult = Await(ioClient.GetAsync<UserDto>("api/x")); }
        catch (Exception ex) { ioThrown = ex; }
        Check(ioThrown is null, "IOException khi đọc/ghi không ném ra khỏi ApiClient" + (ioThrown is null ? "" : $" (ném {ioThrown.GetType().Name})"));
        Check(ioResult is { IsSuccess: false } && Failure(ioResult).Kind == ApiFailureKind.Network, "IOException → Network");
        Eq(1, ioFailures.Failures.Count, "IOException cũng qua bộ xử lý lỗi chung");
    }

    // ---------- Bộ xử lý lỗi của giao diện ----------

    private sealed class FakeToasts(List<string> log) : IToastService
    {
        public ToastViewModel? CurrentToast => null;

        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null)
            => log.Add($"toast:{kind}:{title}:{message}");

        public void Dismiss()
        {
        }
    }

    private sealed class LoggingTokens(List<string> log) : ITokenStore
    {
        public string? Token { get; private set; } = "tok";

        public void Set(string token) => Token = token;

        public void Clear()
        {
            Token = null;
            log.Add("token-cleared");
        }
    }

    private static (UiApiFailureHandler Handler, DemoSessionContext Session, LoggingTokens Tokens, List<string> Log) NewUiHandler(bool signedIn)
    {
        var log = new List<string>();
        var session = new DemoSessionContext();
        if (signedIn)
        {
            session.SignIn(new AuthenticatedUser("U1", "Nguyễn Văn A", "a@b.c", UiRole.Reader));
        }

        session.SessionChanged += (_, _) => log.Add(session.IsSignedIn ? "signed-in" : "signed-out");
        var tokens = new LoggingTokens(log);
        return (new UiApiFailureHandler(session, new FakeToasts(log), tokens), session, tokens, log);
    }

    private static void UiHandler()
    {
        Group("FE-001 · Xử lý lỗi dùng chung của giao diện");

        var (h1, s1, t1, log1) = NewUiHandler(signedIn: true);
        h1.Handle(new ApiFailure(ApiFailureKind.Unauthorized, 401, "Phiên hết hạn."));
        Check(!s1.IsSignedIn && t1.Token is null, "401 khi đang đăng nhập: xóa token và kết thúc phiên");
        Check(log1.Count == 3 && log1[0].StartsWith("toast:Warning") && log1[1] == "token-cleared" && log1[2] == "signed-out",
            "401: báo trước, rồi xóa token, rồi đăng xuất", string.Join(" | ", log1));
        h1.Handle(new ApiFailure(ApiFailureKind.Unauthorized, 401, "Phiên hết hạn."));
        Eq(3, log1.Count, "nhiều request cùng 401 chỉ xử lý một lần (đã đăng xuất thì bỏ qua)");

        var (h2, _, t2, log2) = NewUiHandler(signedIn: false);
        h2.Handle(new ApiFailure(ApiFailureKind.Unauthorized, 401, "Sai email hoặc mật khẩu.", ApiErrorCodes.InvalidCredentials));
        Check(log2.Count == 0 && t2.Token == "tok", "401 khi CHƯA đăng nhập (sai mật khẩu): không toast, không đụng phiên; form đăng nhập tự hiện lỗi");

        var (h3, s3, _, log3) = NewUiHandler(signedIn: true);
        h3.Handle(new ApiFailure(ApiFailureKind.AccountLocked, 403, "Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked));
        Check(log3.Count == 3 && log3[0] == "toast:Danger:Tài khoản bị khóa:Tài khoản của bạn đã bị khóa." && log3[2] == "signed-out" && !s3.IsSignedIn,
            "403 ACCOUNT_LOCKED: hiện thông báo của server rồi đăng xuất", string.Join(" | ", log3));

        var (h4, _, _, log4) = NewUiHandler(signedIn: false);
        h4.Handle(new ApiFailure(ApiFailureKind.AccountLocked, 403, "Tài khoản đã bị khóa.", ApiErrorCodes.AccountLocked));
        Eq(0, log4.Count, "ACCOUNT_LOCKED ngay lúc đăng nhập: để form đăng nhập tự hiển thị, không đăng xuất giả");

        var (h5, s5, _, log5) = NewUiHandler(signedIn: true);
        h5.Handle(new ApiFailure(ApiFailureKind.Forbidden, 403, "Bạn không có quyền."));
        Check(s5.IsSignedIn && log5.Any(l => l.StartsWith("toast:Danger:Không đủ quyền")), "403 khác: toast và giữ phiên");

        var (h6, _, _, log6) = NewUiHandler(signedIn: true);
        var fields = new Dictionary<string, string[]> { ["Email"] = ["Email không hợp lệ."] };
        h6.Handle(new ApiFailure(ApiFailureKind.Validation, 400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed, fields));
        Check(!log6.Any(l => l.StartsWith("toast")), "400 có FieldErrors: không toast (form hiện lỗi cạnh ô nhập)");
        h6.Handle(new ApiFailure(ApiFailureKind.Validation, 400, "Dữ liệu không hợp lệ."));
        Check(log6.Any(l => l.StartsWith("toast:Warning:Dữ liệu không hợp lệ")), "400 không có trường nào: toast thông báo chung");

        var (h7, s7, _, log7) = NewUiHandler(signedIn: true);
        h7.Handle(new ApiFailure(ApiFailureKind.Conflict, 409, "Độc giả đã vượt hạn mức mượn.", ApiErrorCodes.LoanLimitExceeded));
        h7.Handle(new ApiFailure(ApiFailureKind.Conflict, 409, "Có người vừa lấy bản cuối.", ApiErrorCodes.ConcurrencyConflict));
        h7.Handle(new ApiFailure(ApiFailureKind.Conflict, 409, "Lạ.", "MA_LA_CHUA_BIET"));
        Check(log7.Contains("toast:Warning:Vượt hạn mức mượn:Độc giả đã vượt hạn mức mượn."), "409 LOAN_LIMIT_EXCEEDED: toast theo Code");
        Check(log7.Contains("toast:Warning:Có người vừa thao tác trước bạn:Có người vừa lấy bản cuối."), "409 CONCURRENCY_CONFLICT: toast theo Code");
        Check(log7.Contains($"toast:Warning:{ConflictTitles.Default}:Lạ."), "409 mã lạ: tiêu đề chung, vẫn hiện thông báo của server");
        Check(s7.IsSignedIn, "409 không làm mất phiên");

        var (h8, s8, _, log8) = NewUiHandler(signedIn: true);
        h8.Handle(new ApiFailure(ApiFailureKind.Server, 500, ApiFailure.ServerMessage));
        h8.Handle(new ApiFailure(ApiFailureKind.Network, 0, ApiFailure.NetworkMessage));
        h8.Handle(new ApiFailure(ApiFailureKind.NotFound, 404, "Không tìm thấy sách."));
        Check(log8.Count(l => l.StartsWith("toast:Danger:Lỗi hệ thống")) == 2 && log8.Any(l => l.StartsWith("toast:Warning:Không tìm thấy")) && s8.IsSignedIn,
            "5xx/mất mạng: toast lỗi hệ thống; 404: toast; đều giữ phiên");

        Check(Enum.GetValues<ApiFailureKind>().All(kind =>
        {
            var (h, _, _, _) = NewUiHandler(signedIn: true);
            h.Handle(new ApiFailure(kind, 0, "m"));
            return true;
        }), "mọi loại lỗi đều được xử lý, không ném ngoại lệ");

        // Mọi mã 409 trong Contracts đều có tiêu đề riêng (không rơi vào tiêu đề chung do quên cập nhật khi Contracts thêm mã).
        var conflictCodes = typeof(ApiErrorCodes).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetValue(null)!)
            .Except([ApiErrorCodes.ValidationFailed, ApiErrorCodes.InvalidCredentials, ApiErrorCodes.AccountLocked, ApiErrorCodes.SmtpTestFailed])
            .ToList();
        var missing = conflictCodes.Where(c => ConflictTitles.For(c) == ConflictTitles.Default).ToList();
        Check(missing.Count == 0, "mọi mã 409 trong ApiErrorCodes đều có tiêu đề toast", string.Join(", ", missing));
    }

    private static void TokenLifetime()
    {
        Group("FE-001 · Token gắn với vòng đời phiên (review M3)");

        var tokens = new InMemoryTokenStore();
        var session = new DemoSessionContext();
        SessionTokenBinding.Attach(session, tokens);

        // Đăng nhập thật: adapter ghi token rồi mới bắt đầu phiên; sự kiện đăng nhập không được xóa token vừa ghi.
        tokens.Set("jwt-a");
        session.SignIn(new AuthenticatedUser("U1", "Nguyễn Văn A", "a@b.c", UiRole.Reader));
        Eq("jwt-a", tokens.Token, "đăng nhập không xóa token vừa ghi");

        // Người dùng chủ động đăng xuất (ShellViewModel gọi session.SignOut, không qua UiApiFailureHandler).
        session.SignOut();
        Check(tokens.Token is null, "đăng xuất chủ động xóa token: request sau đó không gửi JWT cũ");

        // Người kế tiếp dùng cùng ứng dụng
        tokens.Set("jwt-b");
        session.SignIn(new AuthenticatedUser("U2", "Trần Thị B", "b@b.c", UiRole.Librarian));
        Eq("jwt-b", tokens.Token, "phiên kế tiếp dùng token của mình");
        session.SignOut();
        Check(tokens.Token is null, "đăng xuất lần hai cũng xóa token");

        // Cuối cùng: request thật sau khi đăng xuất không mang Authorization
        var stub = Respond(HttpStatusCode.OK, "{}");
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, tokens, null, stub);
        tokens.Set("jwt-c");
        session.SignIn(new AuthenticatedUser("U3", "Lê C", "c@b.c", UiRole.Admin));
        session.SignOut();
        Await(client.GetAsync<object>("api/x"));
        Check(stub.Requests.Single().Headers.Authorization is null, "sau đăng xuất, request không có header Authorization");
    }

    private static void ServiceResultMapping()
    {
        Group("FE-001 · ApiResult → ServiceResult cho giao diện");

        var fields = new Dictionary<string, string[]> { ["FullName"] = ["Bắt buộc."] };
        var failed = ApiResult<UserDto>.Fail(new ApiFailure(ApiFailureKind.Validation, 400, "Dữ liệu không hợp lệ.", ApiErrorCodes.ValidationFailed, fields))
            .ToServiceResult();
        Check(!failed.Success && failed.Message == "Dữ liệu không hợp lệ." && failed.ErrorCode == ApiErrorCodes.ValidationFailed && failed.FieldErrors?["FullName"][0] == "Bắt buộc.",
            "lỗi 400 → ServiceResult.Fail mang Message, ErrorCode, FieldErrors");

        var conflict = new ApiFailure(ApiFailureKind.Conflict, 409, "Hết sách.", ApiErrorCodes.BookUnavailable).ToServiceResult();
        Check(!conflict.Success && conflict.ErrorCode == ApiErrorCodes.BookUnavailable, "lỗi 409 → ServiceResult.Fail mang ErrorCode để VM phân nhánh");

        var ok = ApiResult<string>.Ok("RS-1001").ToServiceResult();
        Check(ok.Success && ok.Value == "RS-1001" && ok.ErrorCode is null && ok.FieldErrors is null, "thành công → ServiceResult<T>.Ok");
        Check(ApiResult.Ok().ToServiceResult("Đã hủy.").Success, "kết quả không giá trị → ServiceResult.Ok");

        var mock = ServiceResult.Fail("x");
        Check(mock.ErrorCode is null && mock.FieldErrors is null, "ServiceResult của mock không đổi hành vi (ErrorCode/FieldErrors là null)");
    }

    // ---------- Id ----------

    private static void Ids()
    {
        Group("FE-001 · Quy ước id int ↔ string");

        Eq("42", ApiIds.ToUi(42), "int → string");
        Eq(42, ApiIds.ToApi("42"), "string → int");
        Eq(int.MaxValue, ApiIds.ToApi(int.MaxValue.ToString()), "khứ hồi giá trị lớn nhất");
        foreach (var bad in new[] { "", " ", "abc", "-1", "0", "1.5", " 7", "7 ", "+7", "99999999999", "١٢٣", "1e3" })
        {
            Check(!ApiIds.TryToApi(bad, out _), $"id không hợp lệ '{bad}' bị từ chối");
        }

        Check(!ApiIds.TryToApi(null, out _), "null bị từ chối");
        try
        {
            ApiIds.ToApi("RS-1001");
            Check(false, "ToApi với mã hiển thị phải ném");
        }
        catch (FormatException)
        {
            Check(true, "ToApi('RS-1001') ném FormatException (mã hiển thị không phải id)");
        }

        Check(Enumerable.Range(1, 1000).All(i => ApiIds.ToApi(ApiIds.ToUi(i)) == i), "khứ hồi 1..1000 không đổi");
    }

    // ---------- Cấu hình và bộ chọn ----------

    private static string TempFile(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), "libero-settings-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, content);
        return path;
    }

    private static bool ReadFlag(ApiOptions options, string key)
        => (bool)typeof(ApiOptions).GetProperty(key)!.GetValue(options)!;

    private static void Rejects(string name, Func<ApiOptions> load, Type expected)
    {
        try
        {
            load();
            Check(false, name);
        }
        catch (Exception ex) when (ex.GetType() == expected)
        {
            Check(true, name);
        }
    }

    private static void Options()
    {
        Group("FE-001 · Cấu hình ApiOptions và cờ Api:*");

        var defaults = ApiOptions.Load(null);
        Check(!defaults.AnyEnabled, "mặc định mọi cờ tắt (UI chạy mock)");
        Eq("http://localhost:5080/", defaults.BaseUrl, "BaseUrl mặc định khớp cổng của LIBERO.Api");
        Eq(30, defaults.TimeoutSeconds, "thời gian chờ mặc định 30 giây");
        Check(!ApiOptions.Load(Path.Combine(Path.GetTempPath(), "khong-ton-tai.json")).AnyEnabled, "tệp cấu hình không tồn tại thì bỏ qua");

        var file = TempFile("""{ "Api": { "BaseUrl": "https://api.example.com/v1", "UseAuth": true, "UseCatalog": "true", "UseLoans": false, "TimeoutSeconds": 10 } }""");
        var fromFile = ApiOptions.Load(file);
        Check(fromFile.UseAuth && fromFile.UseCatalog && !fromFile.UseLoans && !fromFile.UseUsers, "đọc cờ từ JSON (bool và chuỗi 'true')");
        Eq("https://api.example.com/v1/", fromFile.BaseUrl, "BaseUrl được thêm '/' cuối để ghép đường dẫn tương đối");
        Eq(10, fromFile.TimeoutSeconds, "đọc TimeoutSeconds");

        var env = new Dictionary<string, string> { ["Api__UseAuth"] = "false", ["Api__UseUsers"] = "1", ["Api__BaseUrl"] = "http://10.0.0.5:8080" };
        var merged = ApiOptions.Load(file, name => env.GetValueOrDefault(name));
        Check(!merged.UseAuth && merged.UseUsers && merged.UseCatalog, "biến môi trường thắng tệp; cờ không có trong env giữ giá trị của tệp");
        Eq("http://10.0.0.5:8080/", merged.BaseUrl, "BaseUrl lấy từ biến môi trường");

        Rejects("cờ không phải true/false ('ture') báo lỗi ngay", () => ApiOptions.Load(null, n => n == "Api__UseAuth" ? "ture" : null), typeof(FormatException));
        Rejects("BaseUrl không phải http/https tuyệt đối báo lỗi", () => ApiOptions.Load(null, n => n == "Api__BaseUrl" ? "localhost:5080" : null), typeof(FormatException));
        Rejects("BaseUrl ftp báo lỗi", () => ApiOptions.Load(null, n => n == "Api__BaseUrl" ? "ftp://x.y" : null), typeof(FormatException));
        Rejects("TimeoutSeconds ngoài 1..600 báo lỗi", () => ApiOptions.Load(null, n => n == "Api__TimeoutSeconds" ? "0" : null), typeof(FormatException));
        Rejects("JSON hỏng báo lỗi, không lặng lẽ chạy mock", () => ApiOptions.Load(TempFile("{ hỏng")), typeof(InvalidOperationException));

        foreach (var key in AllFlags)
        {
            var only = ApiOptions.Load(null, n => n == "Api__" + key ? "true" : null);
            Check(ReadFlag(only, key) && only.AnyEnabled, $"cờ Api:{key} bật được");
            Check(AllFlags.Where(k => k != key).All(k => !ReadFlag(only, k)), $"bật Api:{key} không bật nhóm khác");
        }
    }

    private sealed class MockThing;

    private sealed class ApiThing;

    private static void Selector()
    {
        Group("FE-001 · Bộ chọn mock/API (ServiceSelector)");

        var mockCalls = 0;
        var apiCalls = 0;

        object off = ServiceSelector.Pick<object>("Auth", false, () => { mockCalls++; return new MockThing(); }, () => { apiCalls++; return new ApiThing(); });
        Check(off is MockThing && mockCalls == 1 && apiCalls == 0, "cờ tắt → mock, không dựng adapter API");

        object on = ServiceSelector.Pick<object>("Auth", true, () => { mockCalls++; return new MockThing(); }, () => { apiCalls++; return new ApiThing(); });
        Check(on is ApiThing && mockCalls == 1 && apiCalls == 1, "cờ bật → adapter API, không dựng mock");

        object offNoAdapter = ServiceSelector.Pick<object>("Loans", false, () => new MockThing(), api: null);
        Check(offNoAdapter is MockThing, "cờ tắt và chưa có adapter → vẫn chạy mock không lỗi");

        try
        {
            ServiceSelector.Pick<object>("Loans", true, () => new MockThing(), api: null);
            Check(false, "cờ bật mà chưa có adapter phải báo lỗi");
        }
        catch (InvalidOperationException ex)
        {
            Check(ex.Message.Contains("Api:UseLoans") && ex.Message.Contains("Loans"), "cờ bật mà chưa có adapter → báo lỗi nêu rõ cờ và nhóm");
        }

        // Review L4: nhóm gộp nhiều cờ phải nêu đúng tên cờ có thật, không ghép tên nhóm thành cờ không tồn tại.
        try
        {
            ServiceSelector.Pick<object>("Catalog/Books", true, () => new MockThing(), api: null, flags: "Api:UseCatalog hoặc Api:UseBooks");
            Check(false, "nhóm gộp cờ: bật mà chưa có adapter phải báo lỗi");
        }
        catch (InvalidOperationException ex)
        {
            Check(ex.Message.Contains("Api:UseCatalog hoặc Api:UseBooks") && !ex.Message.Contains("Api:UseCatalog/Books"),
                "nhóm gộp cờ → thông báo nêu đúng các cờ có thật");
        }

        // Đường đi đầu-cuối từ cấu hình tới lựa chọn.
        var options = ApiOptions.Load(null, n => n == "Api__UseAuth" ? "true" : null);
        object auth = ServiceSelector.Pick<object>("Auth", options.UseAuth, () => new MockThing(), () => new ApiThing());
        object loans = ServiceSelector.Pick<object>("Loans", options.UseLoans, () => new MockThing(), () => new ApiThing());
        Check(auth is ApiThing && loans is MockThing, "bật Api:UseAuth: Auth dùng API, Loans vẫn mock");
    }
}
