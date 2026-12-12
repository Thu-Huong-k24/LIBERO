using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Dashboard;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reports;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Admin;
using LIBERO.ViewModels.Reports;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using ContractLoanStatus = LIBERO.Contracts.Loans.LoanStatus;
using ContractPagedUsers = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Users.AdminUserDto>;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using UiRole = LIBERO.Models.UserRole;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-307 (nối UI): kiểm thử adapter <see cref="ApiReportService"/> cho <c>GET /api/reports/summary</c> (#40)
/// và <c>GET /api/dashboard</c> (#39) + đếm người dùng theo vai trò (<c>GET /api/admin/users</c>),
/// cùng <see cref="ReportsViewModel"/>, <see cref="AdminDashboardViewModel"/> và cờ <c>Api:UseReports</c>.
/// Chỉ dùng máy chủ giả; không kiểm XAML.
/// </summary>
public static class ApiReportServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        ReportSummaryMappingAndPeriods();
        ReportSummaryEmptyPeriod();
        AdminOverviewMapping();
        FailuresAndInvalidPayloads();
        ViewModelsWithApiReportService();
        FlagSelection();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string PathAndQuery)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request.Method, request.RequestUri!.PathAndQuery));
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

    private static HttpResponseMessage RawJson(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Err(HttpStatusCode status, string? code, string message,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        => Json(status, new ApiError { Status = (int)status, Code = code, Message = message, FieldErrors = fieldErrors });

    private static (ApiReportService Service, DemoSessionContext Session, InMemoryTokenStore Tokens, StubHandler Stub, List<string> Log)
        NewService(Func<HttpRequestMessage, HttpResponseMessage> respond, bool signedIn = true)
    {
        var log = new List<string>();
        var tokens = new InMemoryTokenStore();
        tokens.Set("jwt-admin");
        var session = new DemoSessionContext();
        if (signedIn)
            session.SignIn(new AuthenticatedUser("1", "Trần Văn Kiên", "admin@libero.local", UiRole.Admin));
        SessionTokenBinding.Attach(session, tokens);
        session.SessionChanged += (_, _) => log.Add(session.IsSignedIn ? "signed-in" : "signed-out");

        var stub = new StubHandler(respond);
        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = Base.ToString() },
            tokens,
            new UiApiFailureHandler(session, new RecordingToasts(log), tokens),
            stub);
        return (new ApiReportService(client), session, tokens, stub, log);
    }

    private static ReportSummaryDto SampleSummary(ReportRange range)
    {
        var borrowDate = new DateTimeOffset(2026, 11, 20, 3, 0, 0, TimeSpan.Zero);
        var dueDate = new DateTimeOffset(2026, 12, 4, 16, 59, 59, TimeSpan.Zero);
        return new ReportSummaryDto
        {
            Range = range,
            Borrows = new KpiDto { Current = 42, Previous = 35 },
            OverdueBooks = new KpiDto { Current = 3, Previous = 5 },
            FineRevenue = new KpiDto { Current = 125_000m, Previous = 80_000m },
            BorrowReturnTrend =
            [
                new MonthlyTrendPointDto { Year = 2026, Month = 11, BorrowedCount = 24, ReturnedCount = 19 },
                new MonthlyTrendPointDto { Year = 2026, Month = 10, BorrowedCount = 18, ReturnedCount = 17 }
            ],
            FineRevenueTrend =
            [
                new MonthlyFinePointDto { Year = 2026, Month = 12, Amount = 45_000m },
                new MonthlyFinePointDto { Year = 2026, Month = 11, Amount = 80_000m }
            ],
            TopBooks =
            [
                new TopBookDto { BookId = 15, Title = "Clean Code", AuthorName = "Robert C. Martin", BorrowCount = 14 },
                new TopBookDto { BookId = 22, Title = "Design Patterns", AuthorName = "GoF", BorrowCount = 9 }
            ],
            OverdueLoans =
            [
                new LoanDto
                {
                    LoanId = 305,
                    LoanCode = "TX-0305",
                    ReaderUserCode = "22520007",
                    ReaderName = "Lê Minh Anh",
                    BookCopyId = 77,
                    Barcode = "LB-000077",
                    BookId = 15,
                    BookTitle = "Clean Code",
                    Isbn = "9780132350884",
                    BorrowDate = borrowDate,
                    DueDate = dueDate,
                    RenewCount = 0,
                    Status = ContractLoanStatus.Overdue,
                    OverdueDays = 8,
                    FineAmount = 40_000m,
                    CanRenew = false
                }
            ]
        };
    }

    private static DashboardDto SampleAdminDashboard() => new()
    {
        Role = ContractRole.Admin,
        Admin = new AdminDashboardDto
        {
            UserCount = 34,
            LockedUserCount = 2,
            FinesCollectedThisMonth = 150_000m,
            BorrowsThisMonth = 19,
            MonthlyTrend =
            [
                new MonthlyTrendPointDto { Year = 2026, Month = 7, BorrowedCount = 10, ReturnedCount = 9 },
                new MonthlyTrendPointDto { Year = 2026, Month = 8, BorrowedCount = 12, ReturnedCount = 11 },
                new MonthlyTrendPointDto { Year = 2026, Month = 9, BorrowedCount = 15, ReturnedCount = 13 },
                new MonthlyTrendPointDto { Year = 2026, Month = 10, BorrowedCount = 14, ReturnedCount = 14 },
                new MonthlyTrendPointDto { Year = 2026, Month = 11, BorrowedCount = 21, ReturnedCount = 18 },
                new MonthlyTrendPointDto { Year = 2026, Month = 12, BorrowedCount = 19, ReturnedCount = 12 }
            ],
            RecentActivity =
            [
                new AuditLogDto
                {
                    AuditId = 901,
                    UserCode = "AD0001",
                    UserName = "Trần Văn Kiên",
                    Action = "Đổi cấu hình",
                    TargetType = "SystemConfig",
                    TargetId = "Business",
                    Detail = "{\"before\":{\"maxBooks\":5},\"after\":{\"maxBooks\":6}}",
                    CreatedAt = new DateTimeOffset(2026, 12, 12, 2, 0, 0, TimeSpan.Zero)
                }
            ]
        }
    };

    private static Func<HttpRequestMessage, HttpResponseMessage> AdminDashboardServer(
        DashboardDto? dashboard = null,
        int readers = 28,
        int librarians = 4,
        int admins = 2)
        => req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/dashboard")
                return Json(HttpStatusCode.OK, dashboard ?? SampleAdminDashboard());
            if (path == "/api/admin/users?role=Reader&page=1&pageSize=1")
                return Json(HttpStatusCode.OK, new ContractPagedUsers { Items = [], Page = 1, PageSize = 1, TotalCount = readers });
            if (path == "/api/admin/users?role=Librarian&page=1&pageSize=1")
                return Json(HttpStatusCode.OK, new ContractPagedUsers { Items = [], Page = 1, PageSize = 1, TotalCount = librarians });
            if (path == "/api/admin/users?role=Admin&page=1&pageSize=1")
                return Json(HttpStatusCode.OK, new ContractPagedUsers { Items = [], Page = 1, PageSize = 1, TotalCount = admins });
            return Err(HttpStatusCode.NotFound, null, "404");
        };

    // ---------- Ánh xạ #40 GET /api/reports/summary ----------

    private static void ReportSummaryMappingAndPeriods()
    {
        Group("BE-307 · ApiReportService.GetReportAsync (#40): đủ 3 kỳ, gộp xu hướng, top sách, quá hạn");

        var (svc, _, _, stub, _) = NewService(req =>
        {
            var query = req.RequestUri!.Query;
            var range = query switch
            {
                "?range=Last3Months" => ReportRange.Last3Months,
                "?range=Last6Months" => ReportRange.Last6Months,
                "?range=ThisYear" => ReportRange.ThisYear,
                _ => throw new InvalidOperationException("Unexpected range: " + query)
            };
            return Json(HttpStatusCode.OK, SampleSummary(range));
        });

        foreach (var (period, expectedRange) in new[]
                 {
                     (ReportPeriod.Last3Months, "Last3Months"),
                     (ReportPeriod.Last6Months, "Last6Months"),
                     (ReportPeriod.ThisYear, "ThisYear")
                 })
        {
            var res = Await(svc.GetReportAsync(period));
            Check(res.Success && res.Value is not null, $"{period} → thành công");
            Eq(period, res.Value!.Period, $"{period}: giữ đúng ReportPeriod");
            Eq($"/api/reports/summary?range={expectedRange}", stub.Requests[^1].PathAndQuery, $"{period}: đúng route và query");
        }

        var report = Await(svc.GetReportAsync(ReportPeriod.Last6Months)).Value!;
        Eq(42, report.BorrowedThisMonth, "Borrows.Current → BorrowedThisMonth");
        Eq(35, report.BorrowedPrevMonth, "Borrows.Previous → BorrowedPrevMonth");
        Eq(3, report.OverdueNow, "OverdueBooks.Current → OverdueNow");
        Eq(125_000m, report.FinesThisMonth, "FineRevenue.Current → FinesThisMonth");
        Eq(80_000m, report.FinesPrevMonth, "FineRevenue.Previous → FinesPrevMonth");

        // Kiểm gộp BorrowReturnTrend (T10, T11) + FineRevenueTrend (T11, T12) và sắp tăng dần
        Eq(3, report.Months.Count, "gộp 2 danh sách xu hướng theo (Year, Month) thành 3 tháng T10..T12");
        Eq(new DateTime(2026, 10, 1), report.Months[0].Month, "tháng 10 đứng đầu");
        Eq(18, report.Months[0].Borrowed, "T10 BorrowedCount");
        Eq(17, report.Months[0].Returned, "T10 ReturnedCount");
        Eq(0m, report.Months[0].FinesCollected, "T10 chỉ có mượn/trả → tiền phạt = 0");
        Eq(24, report.Months[1].Borrowed, "T11 BorrowedCount");
        Eq(80_000m, report.Months[1].FinesCollected, "T11 gộp cả mượn/trả và phạt");
        Eq(0, report.Months[2].Borrowed, "T12 chỉ có tiền phạt → mượn = 0");
        Eq(45_000m, report.Months[2].FinesCollected, "T12 Amount");

        Eq(2, report.TopBooks.Count, "TopBooks đủ 2 dòng");
        Eq("15", report.TopBooks[0].BookId, "BookId int → string");
        Eq("Clean Code", report.TopBooks[0].Title, "Title");
        Eq(14, report.TopBooks[0].Loans, "BorrowCount → Loans");

        Eq(1, report.Overdue.Count, "Overdue đủ 1 dòng");
        var od = report.Overdue[0];
        Eq("305", od.LoanId, "LoanId int → string");
        Eq("Clean Code", od.BookTitle, "BookTitle");
        Eq("Lê Minh Anh", od.BorrowerName, "ReaderName → BorrowerName");
        Eq(new DateTimeOffset(2026, 12, 4, 16, 59, 59, TimeSpan.Zero).LocalDateTime, od.DueDate, "DueDate UTC → LocalDateTime");
        Eq(8, od.DaysLate, "OverdueDays từ server → DaysLate");
        Eq(40_000m, od.Fine, "FineAmount từ server → Fine");
    }

    private static void ReportSummaryEmptyPeriod()
    {
        Group("BE-307 · UC-14 [E1]: kỳ rỗng trả KPI = 0 và danh sách rỗng");

        var (svc, _, _, _, _) = NewService(_ => Json(HttpStatusCode.OK, new ReportSummaryDto
        {
            Range = ReportRange.Last3Months,
            Borrows = new KpiDto { Current = 0, Previous = 0 },
            OverdueBooks = new KpiDto { Current = 0, Previous = 0 },
            FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
            BorrowReturnTrend = [],
            TopBooks = [],
            OverdueLoans = [],
            FineRevenueTrend = []
        }));

        var res = Await(svc.GetReportAsync(ReportPeriod.Last3Months));
        Check(res.Success && res.Value is not null, "kỳ rỗng vẫn là thành công");
        var r = res.Value!;
        Check(r.BorrowedThisMonth == 0 && r.BorrowedPrevMonth == 0 && r.OverdueNow == 0 && r.FinesThisMonth == 0m && r.FinesPrevMonth == 0m,
            "mọi KPI bằng 0");
        Check(r.Months.Count == 0 && r.TopBooks.Count == 0 && r.Overdue.Count == 0, "mọi danh sách rỗng");
    }

    // ---------- Ánh xạ #39 GET /api/dashboard (Admin) ----------

    private static void AdminOverviewMapping()
    {
        Group("BE-307 · ApiReportService.GetAdminOverviewAsync (#39 + #9 đếm vai trò)");

        var (svc, _, _, stub, _) = NewService(AdminDashboardServer());
        var res = Await(svc.GetAdminOverviewAsync());

        Check(res.Success && res.Value is not null, "200 → AdminOverview");
        var ov = res.Value!;
        Eq(34, ov.TotalUsers, "UserCount → TotalUsers");
        Eq(2, ov.LockedUsers, "LockedUserCount → LockedUsers");
        Eq(28, ov.Readers, "Readers từ GET /api/admin/users?role=Reader&page=1&pageSize=1");
        Eq(4, ov.Librarians, "Librarians từ GET /api/admin/users?role=Librarian&page=1&pageSize=1");
        Eq(2, ov.Admins, "Admins từ GET /api/admin/users?role=Admin&page=1&pageSize=1");
        Eq(150_000m, ov.FinesThisMonth, "FinesCollectedThisMonth → FinesThisMonth");
        Eq(19, ov.BorrowedThisMonth, "BorrowsThisMonth → BorrowedThisMonth");
        Eq(6, ov.Months.Count, "MonthlyTrend 6 tháng");
        Eq("T7", ov.Months[0].Label, "Label tháng 7");
        Eq(1, ov.Recent.Count, "RecentActivity ánh xạ qua ApiAuditLogService.Map");
        Eq("901", ov.Recent[0].Id, "AuditId → Id");
        Eq("Đổi cấu hình", ov.Recent[0].Action, "Action");
        Eq(AuditCategory.Config, ov.Recent[0].Category, "Category = Config");
        Eq(4, stub.Requests.Count, "1 request dashboard + 3 request đếm vai trò");
    }

    // ---------- Lỗi & payload hỏng ----------

    private static void FailuresAndInvalidPayloads()
    {
        Group("BE-307 · ApiReportService: lỗi HTTP (400/401/403/500), mất mạng, timeout & payload hỏng");

        // 400 có FieldErrors
        var fields = new Dictionary<string, string[]> { ["Range"] = ["Kỳ báo cáo không hợp lệ."] };
        var (s400, _, _, _, _) = NewService(_ => Err(HttpStatusCode.BadRequest, ApiErrorCodes.ValidationFailed, "Dữ liệu không hợp lệ.", fields));
        var r400 = Await(s400.GetReportAsync(ReportPeriod.Last6Months));
        Check(!r400.Success && r400.FieldErrors is not null && r400.FieldErrors.ContainsKey("Range"), "GetReportAsync 400 giữ FieldErrors");

        // 401 → đăng xuất phiên
        var (s401, sess401, tok401, _, log401) = NewService(_ => Err(HttpStatusCode.Unauthorized, null, "Hết phiên."));
        var r401 = Await(s401.GetReportAsync(ReportPeriod.Last6Months));
        Check(!r401.Success && !sess401.IsSignedIn && tok401.Token is null && log401.Contains("signed-out"), "GetReportAsync 401 → Fail + đăng xuất + xóa token");

        var (a401, sessA401, tokA401, _, _) = NewService(_ => Err(HttpStatusCode.Unauthorized, null, "Hết phiên."));
        var ra401 = Await(a401.GetAdminOverviewAsync());
        Check(!ra401.Success && !sessA401.IsSignedIn && tokA401.Token is null, "GetAdminOverviewAsync 401 → Fail + đăng xuất");

        // 403 Forbidden
        var (s403, sess403, _, _, _) = NewService(_ => Err(HttpStatusCode.Forbidden, null, "Không có quyền."));
        Check(!Await(s403.GetReportAsync(ReportPeriod.Last6Months)).Success && sess403.IsSignedIn, "403 thường → Fail nhưng không đăng xuất");

        // 403 ACCOUNT_LOCKED → đăng xuất + ErrorCode
        var (sLock, sessLock, _, _, _) = NewService(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Tài khoản bị khóa."));
        var rLock = Await(sLock.GetAdminOverviewAsync());
        Check(!rLock.Success && rLock.ErrorCode == ApiErrorCodes.AccountLocked && !sessLock.IsSignedIn, "403 ACCOUNT_LOCKED → ErrorCode + đăng xuất");

        // 500
        var (s500, _, _, _, _) = NewService(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("<html>secret</html>") });
        Eq(ApiFailure.ServerMessage, Await(s500.GetReportAsync(ReportPeriod.Last6Months)).Message, "500 → ServerMessage (không lộ HTML)");
        Eq(ApiFailure.ServerMessage, Await(s500.GetAdminOverviewAsync()).Message, "AdminOverview 500 → ServerMessage");

        // Mất mạng
        var (sNet, _, _, _, _) = NewService(_ => throw new HttpRequestException("offline"));
        Eq(ApiFailure.NetworkMessage, Await(sNet.GetReportAsync(ReportPeriod.Last6Months)).Message, "mất mạng → NetworkMessage");
        Eq(ApiFailure.NetworkMessage, Await(sNet.GetAdminOverviewAsync()).Message, "AdminOverview mất mạng → NetworkMessage");

        // Timeout
        var (sTimeout, _, _, _, _) = NewService(_ => throw new TaskCanceledException("timeout"));
        Eq(ApiFailure.TimeoutMessage, Await(sTimeout.GetReportAsync(ReportPeriod.Last6Months)).Message, "timeout → TimeoutMessage");

        // Payload hỏng: GetReportAsync thiếu trường required / null / số lẻ / tháng ngoài 1..12
        var (sMissing, _, _, _, _) = NewService(_ => RawJson(HttpStatusCode.OK, "{}"));
        Eq(ApiFailure.UnexpectedMessage, Await(sMissing.GetReportAsync(ReportPeriod.Last6Months)).Message, "GetReportAsync payload thiếu required → UnexpectedMessage");

        var (sNullProps, _, _, _, _) = NewService(_ => RawJson(HttpStatusCode.OK,
            "{\"range\":\"Last6Months\",\"borrows\":null,\"overdueBooks\":null,\"fineRevenue\":null,\"borrowReturnTrend\":[],\"topBooks\":[],\"overdueLoans\":[],\"fineRevenueTrend\":[]}"));
        Eq(ApiReportService.InvalidResponseMessage, Await(sNullProps.GetReportAsync(ReportPeriod.Last6Months)).Message, "GetReportAsync trường null → InvalidResponseMessage");

        var nonIntSummary = new ReportSummaryDto
        {
            Range = ReportRange.Last3Months,
            Borrows = new KpiDto { Current = 12.5m, Previous = 10 },
            OverdueBooks = new KpiDto { Current = 0, Previous = 0 },
            FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
            BorrowReturnTrend = [],
            TopBooks = [],
            OverdueLoans = [],
            FineRevenueTrend = []
        };
        var (sDecimal, _, _, _, _) = NewService(_ => Json(HttpStatusCode.OK, nonIntSummary));
        Eq(ApiReportService.InvalidResponseMessage, Await(sDecimal.GetReportAsync(ReportPeriod.Last3Months)).Message, "Borrows.Current không phải số nguyên → InvalidResponseMessage");

        var badMonthSummary = new ReportSummaryDto
        {
            Range = ReportRange.Last3Months,
            Borrows = new KpiDto { Current = 1, Previous = 0 },
            OverdueBooks = new KpiDto { Current = 0, Previous = 0 },
            FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
            BorrowReturnTrend = [new MonthlyTrendPointDto { Year = 2026, Month = 13, BorrowedCount = 1, ReturnedCount = 1 }],
            TopBooks = [],
            OverdueLoans = [],
            FineRevenueTrend = []
        };
        var (sBadMonth, _, _, _, _) = NewService(_ => Json(HttpStatusCode.OK, badMonthSummary));
        Eq(ApiReportService.InvalidResponseMessage, Await(sBadMonth.GetReportAsync(ReportPeriod.Last3Months)).Message, "Month = 13 → InvalidResponseMessage");

        // Payload hỏng: GetAdminOverviewAsync sai vai trò / Admin null / tháng sai / lỗi request đếm vai trò
        var wrongRole = new DashboardDto { Role = ContractRole.Librarian, Librarian = new LibrarianDashboardDto { BorrowsToday = 1, ReturnsToday = 1, PendingReservationCount = 0, OverdueLoanCount = 0, PendingReservations = [], LowStockBooks = [] } };
        var (sWrongRole, _, _, _, _) = NewService(_ => Json(HttpStatusCode.OK, wrongRole));
        Eq(ApiReportService.InvalidResponseMessage, Await(sWrongRole.GetAdminOverviewAsync()).Message, "DashboardDto vai trò Librarian → InvalidResponseMessage");

        var nullAdmin = new DashboardDto { Role = ContractRole.Admin, Admin = null };
        var (sNullAdmin, _, _, _, _) = NewService(_ => Json(HttpStatusCode.OK, nullAdmin));
        Eq(ApiReportService.InvalidResponseMessage, Await(sNullAdmin.GetAdminOverviewAsync()).Message, "DashboardDto Admin=null → InvalidResponseMessage");

        var (sCountFail, _, _, _, _) = NewService(req =>
            req.RequestUri!.PathAndQuery == "/api/dashboard"
                ? Json(HttpStatusCode.OK, SampleAdminDashboard())
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Eq(ApiFailure.ServerMessage, Await(sCountFail.GetAdminOverviewAsync()).Message, "một trong 3 request đếm vai trò lỗi 500 → Fail");
    }

    // ---------- ViewModel không sửa vẫn chạy qua ApiReportService ----------

    private static void ViewModelsWithApiReportService()
    {
        Group("BE-307 · ReportsViewModel & AdminDashboardViewModel dùng ApiReportService");

        var (reportSvc, _, _, stub, _) = NewService(req =>
        {
            var range = req.RequestUri!.Query switch
            {
                "?range=Last3Months" => ReportRange.Last3Months,
                "?range=ThisYear" => ReportRange.ThisYear,
                _ => ReportRange.Last6Months
            };
            if (range == ReportRange.ThisYear)
            {
                return Json(HttpStatusCode.OK, new ReportSummaryDto
                {
                    Range = ReportRange.ThisYear,
                    Borrows = new KpiDto { Current = 0, Previous = 0 },
                    OverdueBooks = new KpiDto { Current = 0, Previous = 0 },
                    FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
                    BorrowReturnTrend = [],
                    TopBooks = [],
                    OverdueLoans = [],
                    FineRevenueTrend = []
                });
            }
            return Json(HttpStatusCode.OK, SampleSummary(range));
        });

        var reportVm = new ReportsViewModel(reportSvc, new CsvReportExportService(), new V.FakeFiles(), new V.FakeToasts());
        V.WaitIdle(() => reportVm.IsLoading);
        Eq("42", reportVm.BorrowedText, "ReportsViewModel nạp BorrowedText từ API");
        Eq("3", reportVm.OverdueText, "ReportsViewModel nạp OverdueText từ API");
        Check(reportVm.FinesText.Contains("125"), "ReportsViewModel nạp FinesText từ API");
        Eq(3, reportVm.Labels.Count, "ReportsViewModel có 3 nhãn T10..T12");
        Eq(2, reportVm.TopBooks.Count, "ReportsViewModel nạp TopBooks");
        Eq(1, reportVm.Overdue.Count, "ReportsViewModel nạp Overdue");

        reportVm.SelectedPeriod = reportVm.Periods.First(p => p.Value == ReportPeriod.ThisYear);
        V.WaitIdle(() => reportVm.IsLoading);
        Eq("0", reportVm.BorrowedText, "đổi sang kỳ rỗng ThisYear → KPI = 0");
        Check(!reportVm.HasTopBooks && !reportVm.HasOverdue, "kỳ rỗng → HasTopBooks = false, HasOverdue = false");
        Check(stub.Requests.Any(r => r.PathAndQuery == "/api/reports/summary?range=ThisYear"), "đổi kỳ gửi đúng range=ThisYear");

        var (adminSvc, _, _, _, _) = NewService(AdminDashboardServer(readers: 28, librarians: 4, admins: 2));
        var adminVm = new AdminDashboardViewModel(adminSvc, new V.FakeSession(), new V.FakeNav());
        V.WaitIdle(() => adminVm.IsLoading);
        Eq("34", adminVm.UsersText, "AdminDashboardViewModel UsersText");
        Eq("2", adminVm.LockedText, "AdminDashboardViewModel LockedText");
        Eq("28 độc giả · 4 thủ thư · 2 quản trị", adminVm.UsersDetail, "AdminDashboardViewModel UsersDetail khớp 3 đếm vai trò");
        Eq("19", adminVm.BorrowedText, "AdminDashboardViewModel BorrowedText");
        Eq(6, adminVm.Labels.Count, "AdminDashboardViewModel Labels 6 tháng");
        Eq(1, adminVm.Recent.Count, "AdminDashboardViewModel RecentActivity");
    }

    // ---------- Cờ cấu hình ----------

    private static void FlagSelection()
    {
        Group("BE-307 · Cờ Api:UseReports bật/tắt được; tắt thì quay về mock");

        var client = ApiClientFactory.Create(new ApiOptions(), new InMemoryTokenStore());
        var off = ServiceSelector.Pick<IReportService>("Reports", useApi: false, () => new MockReportService(), () => new ApiReportService(client));
        var on = ServiceSelector.Pick<IReportService>("Reports", useApi: true, () => new MockReportService(), () => new ApiReportService(client));

        Check(off is MockReportService, "cờ tắt → MockReportService");
        Check(on is ApiReportService, "cờ bật → ApiReportService");
    }
}
