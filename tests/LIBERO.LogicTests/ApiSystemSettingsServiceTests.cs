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
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-106, BE-107 (nối UI): adapter <see cref="ApiSystemSettingsService"/> cho <c>GET /api/admin/config</c> (CONTRACT_MAPPING #42, UC-15, FR-CFG-01).
/// Kiểm: ánh xạ <c>SystemConfigDto</c> → <c>SystemSettings</c> (App Password chỉ thành ô che, NFR-05), request gửi đi, từng loại lỗi
/// (401, 403, 403 ACCOUNT_LOCKED, 500, mất mạng, phản hồi thiếu trường), lưu tham số/SMTP và gửi thử (BE-107: body gửi đi, App Password, 400 FieldErrors, 502 SMTP_TEST_FAILED),
/// màn Cấu hình chạy với adapter không đổi ViewModel, cờ <c>Api:UseConfig</c> bật/tắt. Chỉ dùng máy chủ giả; không kiểm XAML.
/// </summary>
public static class ApiSystemSettingsServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        Mapping();
        Failures();
        Writes();
        WriteFailures();
        ViewModelIntegration();
        FlagSelection();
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

    private sealed class RecordingToasts(List<string> log) : IToastService
    {
        public ToastViewModel? CurrentToast => null;
        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null) => log.Add($"toast:{kind}:{message}");
        public void Dismiss() { }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static StubHandler Respond(HttpStatusCode status, object body) => new(_ => Task.FromResult(Json(status, body)));

    private static ApiError Error(int status, string message, string? code = null) => new() { Status = status, Message = message, Code = code };

    private static SystemConfigDto Dto(bool passwordSet = true) => new()
    {
        Business = new BusinessParametersDto { MaxBooks = 3, LoanDays = 21, FineRate = 7500m, ReserveHours = 48 },
        Smtp = new SmtpSettingsDto
        {
            Server = "smtp.gmail.com", Port = 465, SenderEmail = "thuvien@example.com", EnableSsl = false, IsAppPasswordSet = passwordSet
        }
    };

    private static (ApiSystemSettingsService Service, List<string> Log) New(StubHandler stub)
    {
        var log = new List<string>();
        var tokens = new InMemoryTokenStore();
        var session = new DemoSessionContext();
        session.SignIn(new AuthenticatedUser("1", "Quản trị viên", "admin@libero.local", UiRole.Admin));
        session.SessionChanged += (_, _) => log.Add(session.IsSignedIn ? "signed-in" : "signed-out");
        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = Base.ToString() }, tokens, new UiApiFailureHandler(session, new RecordingToasts(log), tokens), stub);
        return (new ApiSystemSettingsService(client), log);
    }

    // ---------- Ánh xạ ----------

    private static void Mapping()
    {
        Group("BE-106 · GetAsync: SystemConfigDto → SystemSettings");

        var stub = Respond(HttpStatusCode.OK, Dto());
        var (service, _) = New(stub);
        var result = Await(service.GetAsync());

        Check(result.Success && result.Value is not null, "200: thành công");
        Eq(HttpMethod.Get, stub.Requests[0].Method, "gửi GET");
        Eq("/api/admin/config", stub.Requests[0].RequestUri!.AbsolutePath, "đúng route #42");
        var s = result.Value!;
        Eq(3, s.MaxActiveLoans, "MaxBooks → MaxActiveLoans");
        Eq(21, s.LoanDays, "LoanDays → LoanDays");
        Eq(7500m, s.FinePerDay, "FineRate → FinePerDay");
        Eq(48, s.ReservationHoldHours, "ReserveHours → ReservationHoldHours");
        Eq("smtp.gmail.com", s.SmtpHost, "Server → SmtpHost");
        Eq(465, s.SmtpPort, "Port → SmtpPort");
        Eq("thuvien@example.com", s.SmtpUser, "SenderEmail → SmtpUser");
        Check(!s.SmtpUseSsl, "EnableSsl=false → SmtpUseSsl=false");
        Eq(ApiSystemSettingsService.PasswordPlaceholder, s.SmtpPassword, "IsAppPasswordSet=true → ô mật khẩu là giá trị giữ chỗ, không phải mật khẩu thật");

        var defaults = new SystemSettings();
        Check(s.RenewDays == defaults.RenewDays && s.MaxRenewals == defaults.MaxRenewals && s.ProcessingFee == defaults.ProcessingFee
              && s.OpeningHours == defaults.OpeningHours && s.SmtpSenderName == defaults.SmtpSenderName,
            "trường không có trong hợp đồng giữ hằng số nghiệp vụ mặc định");

        var (unset, _) = New(Respond(HttpStatusCode.OK, Dto(passwordSet: false)));
        Eq(string.Empty, Await(unset.GetAsync()).Value!.SmtpPassword, "IsAppPasswordSet=false → ô mật khẩu trống");

        var (missing, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"business\":null,\"smtp\":null}", Encoding.UTF8, "application/json")
        })));
        var bad = Await(missing.GetAsync());
        Check(!bad.Success && bad.Message == ApiSystemSettingsService.InvalidResponseMessage, "phản hồi thiếu Business/Smtp → lỗi rõ ràng, không ném NullReference");
    }

    // ---------- Lỗi ----------

    private static void Failures()
    {
        Group("BE-106 · Lỗi GET /api/admin/config → kết quả cho UI");

        var (s401, l401) = New(Respond(HttpStatusCode.Unauthorized, Error(401, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.")));
        var r401 = Await(s401.GetAsync());
        Check(!r401.Success && r401.Value is null, "401: thất bại");
        Check(l401.Contains("signed-out"), "401: đăng xuất về màn đăng nhập (xử lý chung)");

        var (s403, l403) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Bạn không có quyền thực hiện thao tác này.")));
        var r403 = Await(s403.GetAsync());
        Check(!r403.Success && !l403.Contains("signed-out"), "403 sai vai trò: thất bại, không đăng xuất");

        var (lock403, lockLog) = New(Respond(HttpStatusCode.Forbidden, Error(403, "Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked)));
        var rLock = Await(lock403.GetAsync());
        Check(!rLock.Success && rLock.ErrorCode == ApiErrorCodes.AccountLocked, "403 ACCOUNT_LOCKED: thất bại kèm mã");
        Check(lockLog.Contains("signed-out"), "403 ACCOUNT_LOCKED: báo rồi đăng xuất");

        var (s500, _) = New(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>stack trace bí mật</html>")
        })));
        var r500 = Await(s500.GetAsync());
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "500: thông báo chung, không lộ nội dung máy chủ");

        var (net, _) = New(new StubHandler(_ => throw new HttpRequestException("mất mạng")));
        Eq(ApiFailure.NetworkMessage, Await(net.GetAsync()).Message, "mất mạng: thông báo kết nối");
    }

    // ---------- Thao tác ghi (BE-107) ----------

    private static StubHandler ConfigServer(Func<HttpRequestMessage, string, HttpResponseMessage>? onWrite = null)
        => new(req =>
        {
            if (req.Method == HttpMethod.Get)
                return Task.FromResult(Json(HttpStatusCode.OK, Dto()));
            var body = req.Content is null ? string.Empty : req.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return Task.FromResult(onWrite?.Invoke(req, body)
                ?? (req.Method == HttpMethod.Put ? Json(HttpStatusCode.OK, Dto()) : new HttpResponseMessage(HttpStatusCode.OK)));
        });

    private static void Writes()
    {
        Group("BE-107 · SaveBusinessAsync / SaveSmtpAsync / SendTestEmailAsync → PUT /api/admin/config, POST smtp-test");

        var bodies = new List<string>();
        var stub = ConfigServer((_, body) => { bodies.Add(body); return null!; });
        var (service, _) = New(stub);

        var settings = new SystemSettings { MaxActiveLoans = 4, LoanDays = 21, FinePerDay = 6000m, ReservationHoldHours = 48 };
        var business = Await(service.SaveBusinessAsync(settings));
        Check(business.Success && business.Message == ApiSystemSettingsService.BusinessSavedMessage, "lưu tham số: thành công kèm thông báo");
        Eq(HttpMethod.Put, stub.Requests[^1].Method, "lưu tham số gửi PUT");
        Eq("/api/admin/config", stub.Requests[^1].RequestUri!.AbsolutePath, "đúng route #43");
        using (var doc = JsonDocument.Parse(bodies[^1]))
        {
            var b = doc.RootElement.GetProperty("business");
            Check(b.GetProperty("maxBooks").GetInt32() == 4 && b.GetProperty("loanDays").GetInt32() == 21
                  && b.GetProperty("fineRate").GetDecimal() == 6000m && b.GetProperty("reserveHours").GetInt32() == 48,
                "body Business: MaxActiveLoans/LoanDays/FinePerDay/ReservationHoldHours → MaxBooks/LoanDays/FineRate/ReserveHours");
            Check(!doc.RootElement.TryGetProperty("smtp", out var smtpPart) || smtpPart.ValueKind == JsonValueKind.Null, "lưu tham số không gửi nhóm Smtp");
        }

        var keep = new SystemSettings { SmtpHost = " smtp.gmail.com ", SmtpPort = 587, SmtpUser = "thuvien@example.com", SmtpUseSsl = true, SmtpPassword = ApiSystemSettingsService.PasswordPlaceholder };
        var smtp = Await(service.SaveSmtpAsync(keep));
        Check(smtp.Success && smtp.Message == ApiSystemSettingsService.SmtpSavedMessage, "lưu SMTP: thành công kèm thông báo");
        using (var doc = JsonDocument.Parse(bodies[^1]))
        {
            var m = doc.RootElement.GetProperty("smtp");
            Check(m.GetProperty("server").GetString() == "smtp.gmail.com" && m.GetProperty("port").GetInt32() == 587
                  && m.GetProperty("senderEmail").GetString() == "thuvien@example.com" && m.GetProperty("enableSsl").GetBoolean(),
                "body Smtp: SmtpHost (đã cắt khoảng trắng)/SmtpPort/SmtpUser/SmtpUseSsl");
            Check(m.GetProperty("appPassword").ValueKind == JsonValueKind.Null, "ô mật khẩu còn ******** → AppPassword = null (giữ mật khẩu cũ, D-19)");
        }

        Await(service.SaveSmtpAsync(new SystemSettings { SmtpHost = "smtp.gmail.com", SmtpUser = "a@b.vn", SmtpPassword = "" }));
        using (var doc = JsonDocument.Parse(bodies[^1]))
            Check(doc.RootElement.GetProperty("smtp").GetProperty("appPassword").ValueKind == JsonValueKind.Null, "ô mật khẩu rỗng → AppPassword = null");

        Await(service.SaveSmtpAsync(new SystemSettings { SmtpHost = "smtp.gmail.com", SmtpUser = "a@b.vn", SmtpPassword = "abcd efgh ijkl mnop" }));
        using (var doc = JsonDocument.Parse(bodies[^1]))
            Eq("abcd efgh ijkl mnop", doc.RootElement.GetProperty("smtp").GetProperty("appPassword").GetString(), "nhập mật khẩu mới → gửi nguyên văn (kể cả khoảng trắng)");

        var test = Await(service.SendTestEmailAsync(new SystemSettings(), "nguoi-khac@example.com"));
        Check(test.Success && test.Message == ApiSystemSettingsService.TestEmailSentMessage, "gửi thử: thành công, thông báo nói rõ gửi tới Admin đang đăng nhập (D-15)");
        Eq(HttpMethod.Post, stub.Requests[^1].Method, "gửi thử dùng POST");
        Eq("/api/admin/config/smtp-test", stub.Requests[^1].RequestUri!.AbsolutePath, "đúng route #44");
        Check(string.IsNullOrEmpty(bodies[^1]), "gửi thử không có body (không gửi địa chỉ người nhận)");
    }

    private static void WriteFailures()
    {
        Group("BE-107 · Lỗi khi lưu / gửi thử → kết quả cho UI");

        var fields = new Dictionary<string, string[]> { ["Business.MaxBooks"] = ["Số sách mượn tối đa phải từ 1 đến 50."] };
        var (s400, l400) = New(ConfigServer((_, _) => Json(HttpStatusCode.BadRequest,
            new ApiError { Status = 400, Message = "Dữ liệu không hợp lệ.", Code = ApiErrorCodes.ValidationFailed, FieldErrors = fields })));
        var r400 = Await(s400.SaveBusinessAsync(new SystemSettings { MaxActiveLoans = 51 }));
        Check(!r400.Success && r400.Message == "Số sách mượn tối đa phải từ 1 đến 50.", "400: hiện thông báo của trường thay cho câu chung");
        Check(r400.FieldErrors?.ContainsKey("Business.MaxBooks") == true, "400: giữ FieldErrors");
        Eq(0, l400.Count(x => x.StartsWith("toast")), "400 có FieldErrors: không toast");

        var (s403, l403) = New(ConfigServer((_, _) => Json(HttpStatusCode.Forbidden, Error(403, "Bạn không có quyền thực hiện thao tác này."))));
        Check(!Await(s403.SaveSmtpAsync(new SystemSettings())).Success && !l403.Contains("signed-out"), "403: thất bại, không đăng xuất");

        var (s401, l401) = New(ConfigServer((_, _) => Json(HttpStatusCode.Unauthorized, Error(401, "Hết phiên."))));
        Check(!Await(s401.SaveBusinessAsync(new SystemSettings())).Success && l401.Contains("signed-out"), "401: thất bại và đăng xuất");

        var (sLock, lLock) = New(ConfigServer((_, _) => Json(HttpStatusCode.Forbidden, Error(403, "Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked))));
        var rLock = Await(sLock.SendTestEmailAsync(new SystemSettings(), ""));
        Check(!rLock.Success && rLock.ErrorCode == ApiErrorCodes.AccountLocked && lLock.Contains("signed-out"), "403 ACCOUNT_LOCKED: báo rồi đăng xuất");

        const string smtpMessage = "Gửi email thử thất bại: Máy chủ SMTP từ chối đăng nhập (sai địa chỉ gửi hoặc App Password).";
        var (s502, _) = New(ConfigServer((_, _) => Json(HttpStatusCode.BadGateway, Error(502, smtpMessage, ApiErrorCodes.SmtpTestFailed))));
        var r502 = Await(s502.SendTestEmailAsync(new SystemSettings(), ""));
        Check(!r502.Success && r502.ErrorCode == ApiErrorCodes.SmtpTestFailed, "502 SMTP_TEST_FAILED: thất bại kèm mã");
        Eq(smtpMessage, r502.Message, "502 SMTP_TEST_FAILED: hiện lỗi kết nối SMTP của máy chủ (UC-15 [E2])");

        var (s500, _) = New(ConfigServer((_, _) => Json(HttpStatusCode.InternalServerError, Error(500, "stack trace bí mật"))));
        Eq(ApiFailure.ServerMessage, Await(s500.SaveBusinessAsync(new SystemSettings())).Message, "500 khác: vẫn chỉ hiện thông báo chung");

        var (net, _) = New(new StubHandler(_ => throw new HttpRequestException("mất mạng")));
        Eq(ApiFailure.NetworkMessage, Await(net.SaveSmtpAsync(new SystemSettings())).Message, "mất mạng: thông báo kết nối");
    }

    // ---------- ViewModel ----------

    private static void ViewModelIntegration()
    {
        Group("BE-106/BE-107 · SystemConfigViewModel chạy với ApiSystemSettingsService (không đổi ViewModel)");

        var puts = new List<string>();
        var (service, _) = New(ConfigServer((req, body) => { if (req.Method == HttpMethod.Put) puts.Add(body); return null!; }));
        var toasts = new Phase7VmTests.FakeToasts();
        var vm = new SystemConfigViewModel(service, new MockAuditLogService(), new Phase7VmTests.FakeDialogs(), toasts);
        Phase7VmTests.WaitIdle(() => vm.IsLoading);

        Check(!vm.HasError, "tải cấu hình từ API không lỗi");
        Eq("3", vm.MaxLoansText, "ô MaxBooks hiện giá trị server");
        Eq("21", vm.LoanDaysText, "ô LoanDays hiện giá trị server");
        Eq("7500", vm.FineRateText, "ô FineRate hiện giá trị server");
        Eq("48", vm.HoldHoursText, "ô ReserveHours hiện giá trị server");
        Eq("smtp.gmail.com", vm.SmtpHost, "ô máy chủ SMTP");
        Eq("465", vm.SmtpPortText, "ô cổng SMTP");
        Eq(SystemConfigViewModel.PasswordMask, vm.SmtpPassword, "App Password đã đặt: ô mật khẩu che, không có giá trị thật");

        vm.MaxLoansText = "4";
        vm.SaveBusinessCommand.Execute(null);
        Phase7VmTests.WaitFor(() => toasts.Shown.Any(t => t.Kind == ToastKind.Success));
        Check(!vm.HasBusinessError && toasts.Shown.Any(t => t.Message == ApiSystemSettingsService.BusinessSavedMessage), "bấm Lưu tham số: PUT thành công, toast 'Đã cập nhật cấu hình'");
        Check(puts.Count == 1 && puts[0].Contains("\"maxBooks\":4"), "VM gửi MaxBooks = 4 lên server");

        vm.SmtpHost = "smtp.office365.com";
        vm.SaveSmtpCommand.Execute(null);
        Phase7VmTests.WaitFor(() => toasts.Shown.Any(t => t.Message == ApiSystemSettingsService.SmtpSavedMessage));
        Check(!vm.HasSmtpError && puts.Count == 2 && puts[1].Contains("smtp.office365.com") && puts[1].Contains("\"appPassword\":null"),
            "bấm Lưu SMTP không đổi mật khẩu: gửi AppPassword = null, không gửi ********");
        Check(!puts[1].Contains("********"), "không bao giờ gửi chuỗi che mật khẩu lên server");

        vm.SmtpPassword = string.Empty;
        vm.SaveSmtpCommand.Execute(null);
        Phase7VmTests.WaitFor(() => puts.Count == 3);
        Check(!vm.HasSmtpError && puts[2].Contains("\"clearAppPassword\":true") && puts[2].Contains("\"appPassword\":null"),
            "Issue #38 · chủ động xóa trống ô App Password đã lưu: gửi ClearAppPassword = true");

        var (failing, _) = New(Respond(HttpStatusCode.InternalServerError, Error(500, "boom")));
        var errorVm = new SystemConfigViewModel(failing, new MockAuditLogService(), new Phase7VmTests.FakeDialogs(), new Phase7VmTests.FakeToasts());
        Phase7VmTests.WaitIdle(() => errorVm.IsLoading);
        Check(errorVm.HasError, "API lỗi 500: màn Cấu hình ở trạng thái lỗi, không hiện số liệu mặc định như thể của server");
        LoanPolicy.ResetDefaults();
    }

    // ---------- Cờ ----------

    private static void FlagSelection()
    {
        Group("BE-106 · Cờ Api:UseConfig bật/tắt");

        var apiBuilt = false;
        var (service, _) = New(Respond(HttpStatusCode.OK, Dto()));

        var off = ServiceSelector.Pick<ISystemSettingsService>("Config", useApi: false, () => new MockSystemSettingsService(), () =>
        {
            apiBuilt = true;
            return service;
        });
        Check(off is MockSystemSettingsService && !apiBuilt, "cờ tắt: dùng mock, không dựng adapter API");
        Check(Await(off.GetAsync()).Success, "cờ tắt: mock tải cấu hình bình thường, không cần mạng");

        var on = ServiceSelector.Pick<ISystemSettingsService>("Config", useApi: true, () => new MockSystemSettingsService(), () => service);
        Check(on is ApiSystemSettingsService, "cờ bật: dùng ApiSystemSettingsService");

        var fromFile = ApiOptions.Load(null, name => name == "Api__UseConfig" ? "true" : null);
        Check(fromFile.UseConfig, "biến môi trường Api__UseConfig=true bật cờ");
    }
}
