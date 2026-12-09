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
/// BE-106 (nối UI): adapter <see cref="ApiSystemSettingsService"/> cho <c>GET /api/admin/config</c> (CONTRACT_MAPPING #42, UC-15, FR-CFG-01).
/// Kiểm: ánh xạ <c>SystemConfigDto</c> → <c>SystemSettings</c> (App Password chỉ thành ô che, NFR-05), request gửi đi, từng loại lỗi
/// (401, 403, 403 ACCOUNT_LOCKED, 500, mất mạng, phản hồi thiếu trường), ba thao tác ghi chưa có endpoint (BE-107) báo lỗi mà không gọi mạng,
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
        WritesNotYetAvailable();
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

    // ---------- Thao tác ghi (BE-107 chưa có) ----------

    private static void WritesNotYetAvailable()
    {
        Group("BE-106 · Lưu/gửi thử khi bật Api:UseConfig: báo chưa hỗ trợ, không gọi mạng, không giả vờ đã lưu");

        var stub = Respond(HttpStatusCode.OK, Dto());
        var (service, _) = New(stub);
        var settings = new SystemSettings();

        var business = Await(service.SaveBusinessAsync(settings));
        var smtp = Await(service.SaveSmtpAsync(settings));
        var test = Await(service.SendTestEmailAsync(settings, "admin@example.com"));

        Check(!business.Success && business.Message == ApiSystemSettingsService.WriteNotAvailableMessage, "SaveBusinessAsync: thất bại kèm lý do");
        Check(!smtp.Success && smtp.Message == ApiSystemSettingsService.WriteNotAvailableMessage, "SaveSmtpAsync: thất bại kèm lý do");
        Check(!test.Success && test.Message == ApiSystemSettingsService.WriteNotAvailableMessage, "SendTestEmailAsync: thất bại kèm lý do");
        Eq(0, stub.Requests.Count, "không gửi request nào");
    }

    // ---------- ViewModel ----------

    private static void ViewModelIntegration()
    {
        Group("BE-106 · SystemConfigViewModel chạy với ApiSystemSettingsService (không đổi ViewModel)");

        var (service, _) = New(Respond(HttpStatusCode.OK, Dto()));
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
        Phase7VmTests.WaitFor(() => vm.HasBusinessError);
        Eq(ApiSystemSettingsService.WriteNotAvailableMessage, vm.BusinessError, "bấm Lưu: hiện lý do chưa hỗ trợ cạnh form, không toast thành công");
        Check(!toasts.Shown.Any(t => t.Kind == ToastKind.Success), "không có toast 'đã lưu'");

        var (failing, _) = New(Respond(HttpStatusCode.InternalServerError, Error(500, "boom")));
        var errorVm = new SystemConfigViewModel(failing, new MockAuditLogService(), new Phase7VmTests.FakeDialogs(), new Phase7VmTests.FakeToasts());
        Phase7VmTests.WaitIdle(() => errorVm.IsLoading);
        Check(errorVm.HasError, "API lỗi 500: màn Cấu hình ở trạng thái lỗi, không hiện số liệu mặc định như thể của server");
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
