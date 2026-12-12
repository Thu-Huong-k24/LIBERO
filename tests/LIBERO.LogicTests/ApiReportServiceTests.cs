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
using LIBERO.Contracts.Users;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.ViewModels.Admin;
using LIBERO.ViewModels.Reports;
using static LIBERO.LogicTests.T;
using ContractPagedUsers = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Users.AdminUserDto>;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using ContractLoanStatus = LIBERO.Contracts.Loans.LoanStatus;
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-307 (nối UI): kiểm <see cref="ApiReportService"/> (<c>GET /api/reports/summary</c>, <c>GET /api/dashboard</c>),
/// <see cref="ReportsViewModel"/>, <see cref="AdminDashboardViewModel"/> và cờ <c>Api:UseReports</c>.
/// </summary>
public static class ApiReportServiceTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        SummaryMappingAndPeriods();
        SummaryEmptyPeriodAndErrors();
        AdminOverviewMappingAndRoleCounts();
        AdminOverviewErrors();
        ViewModelsAndFlag();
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

    private static (ApiReportService Service, StubHandler Stub, List<string> Events) New(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var stub = new StubHandler(respond);
        var events = new List<string>();
        var tokens = new InMemoryTokenStore();
        tokens.Set("jwt");
        var session = new DemoSessionContext();
        session.SignIn(new AuthenticatedUser("1", "Quản trị", "admin@libero.vn", UiRole.Admin));
        session.SessionChanged += (_, _) => { if (!session.IsSignedIn) events.Add("signed-out"); };
        SessionTokenBinding.Attach(session, tokens);

        var client = ApiClientFactory.Create(
            new ApiOptions { BaseUrl = "http://localhost:5080/" },
            tokens,
            new UiApiFailureHandler(session, new Phase7VmTests.FakeToasts(), tokens),
            stub);
        return (new ApiReportService(client), stub, events);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static ReportSummaryDto SampleSummary(ReportRange range = ReportRange.Last3Months)
    {
        var due = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
        return new ReportSummaryDto
        {
            Range = range,
            Borrows = new KpiDto { Current = 21m, Previous = 14m },
            OverdueBooks = new KpiDto { Current = 2m, Previous = 3m },
            FineRevenue = new KpiDto { Current = 35_000m, Previous = 10_000m },
            BorrowReturnTrend =
            [
                new MonthlyTrendPointDto { Year = 2026, Month = 4, BorrowedCount = 10, ReturnedCount = 6 },
                new MonthlyTrendPointDto { Year = 2026, Month = 5, BorrowedCount = 7, ReturnedCount = 5 },
                new MonthlyTrendPointDto { Year = 2026, Month = 6, BorrowedCount = 4, ReturnedCount = 2 }
            ],
            FineRevenueTrend =
            [
                new MonthlyFinePointDto { Year = 2026, Month = 4, Amount = 0m },
                new MonthlyFinePointDto { Year = 2026, Month = 5, Amount = 15_000m },
                new MonthlyFinePointDto { Year = 2026, Month = 6, Amount = 20_000m }
            ],
            TopBooks =
            [
                new TopBookDto { BookId = 7, Title = "Clean Code", AuthorName = "Robert C. Martin", BorrowCount = 6 },
                new TopBookDto { BookId = 9, Title = "Refactoring", AuthorName = "Martin Fowler", BorrowCount = 4 }
            ],
            OverdueLoans =
            [
                new LoanDto
                {
                    LoanId = 101, LoanCode = "TX-2501", ReaderUserCode = "22520001", ReaderName = "Nguyễn Văn An",
                    BookCopyId = 50, Barcode = "LB-000050", BookId = 7, BookTitle = "Clean Code", Isbn = "9780132350884",
                    BorrowDate = due.AddDays(-14), DueDate = due, RenewCount = 0, Status = ContractLoanStatus.Overdue,
                    OverdueDays = 10, FineAmount = 50_000m, CanRenew = false
                },
                new LoanDto
                {
                    LoanId = 102, LoanCode = string.Empty, ReaderUserCode = "22520002", ReaderName = "Trần Thị Bình",
                    BookCopyId = 51, Barcode = "LB-000051", BookId = 9, BookTitle = "Refactoring", Isbn = "9780134757599",
                    BorrowDate = due.AddDays(-10), DueDate = due.AddDays(1), RenewCount = 0, Status = ContractLoanStatus.Overdue,
                    OverdueDays = 3, FineAmount = 15_000m, CanRenew = false
                }
            ]
        };
    }

    private static ContractPagedUsers EmptyUserPage(int total) => new()
    {
        Items = [],
        Page = 1,
        PageSize = 1,
        TotalCount = total
    };

    private static void SummaryMappingAndPeriods()
    {
        Group("BE-307 · GetReportAsync ánh xạ 3 kỳ báo cáo, KPI, xu hướng, top sách và quá hạn");

        var (svc, stub, _) = New(req =>
        {
            var q = req.RequestUri!.Query;
            var range = q.Contains("Last3Months") ? ReportRange.Last3Months
                : q.Contains("ThisYear") ? ReportRange.ThisYear
                : ReportRange.Last6Months;
            return Json(HttpStatusCode.OK, SampleSummary(range));
        });

        var r3 = Await(svc.GetReportAsync(ReportPeriod.Last3Months));
        Check(r3.Success, "Last3Months thành công");
        Eq("/api/reports/summary?range=Last3Months", stub.Paths[0], "truyền query range=Last3Months");

        var r6 = Await(svc.GetReportAsync(ReportPeriod.Last6Months));
        Check(r6.Success, "Last6Months thành công");
        Eq("/api/reports/summary?range=Last6Months", stub.Paths[1], "truyền query range=Last6Months");

        var ry = Await(svc.GetReportAsync(ReportPeriod.ThisYear));
        Check(ry.Success, "ThisYear thành công");
        Eq("/api/reports/summary?range=ThisYear", stub.Paths[2], "truyền query range=ThisYear");

        var data = r3.Value!;
        Eq(ReportPeriod.Last3Months, data.Period, "giữ đúng kỳ báo cáo");
        Eq(21, data.BorrowedThisMonth, "KPI Borrowed hiện tại");
        Eq(14, data.BorrowedPrevMonth, "KPI Borrowed kỳ trước");
        Eq(2, data.OverdueNow, "KPI Overdue");
        Eq(35_000m, data.FinesThisMonth, "KPI Fines hiện tại");
        Eq(10_000m, data.FinesPrevMonth, "KPI Fines kỳ trước");

        Eq(3, data.Months.Count, "3 điểm tháng ghép BorrowReturnTrend + FineRevenueTrend");
        Check(data.Months[1].Month == new DateTime(2026, 5, 1)
              && data.Months[1].Borrowed == 7
              && data.Months[1].Returned == 5
              && data.Months[1].FinesCollected == 15_000m,
            "ghép đúng số mượn/trả/phạt tháng 5");

        Eq(2, data.TopBooks.Count, "ánh xạ TopBooks");
        Check(data.TopBooks[0] == new TopBookRow("7", "Clean Code", 6), "BookId chuyển sang UI id");

        Eq(2, data.Overdue.Count, "ánh xạ Overdue");
        Eq("TX-2501", data.Overdue[0].LoanId, "ưu tiên LoanCode");
        Eq("102", data.Overdue[1].LoanId, "thiếu LoanCode thì rơi về id số");
        Eq(50_000m, data.Overdue[0].Fine, "giữ tiền phạt tạm tính của server");
    }

    private static void SummaryEmptyPeriodAndErrors()
    {
        Group("BE-307 · Kỳ rỗng (UC-14 [E1]) và lỗi GET /api/reports/summary");

        var (emptySvc, _, _) = New(_ => Json(HttpStatusCode.OK, new ReportSummaryDto
        {
            Range = ReportRange.Last6Months,
            Borrows = new KpiDto { Current = 0m, Previous = 0m },
            OverdueBooks = new KpiDto { Current = 0m, Previous = 0m },
            FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
            BorrowReturnTrend = [],
            TopBooks = [],
            OverdueLoans = [],
            FineRevenueTrend = []
        }));

        var empty = Await(emptySvc.GetReportAsync(ReportPeriod.Last6Months));
        Check(empty.Success
              && empty.Value!.BorrowedThisMonth == 0
              && empty.Value.Months.Count == 0
              && empty.Value.TopBooks.Count == 0
              && empty.Value.Overdue.Count == 0,
            "kỳ rỗng → KPI 0 và 3 danh sách rỗng");

        var (bad, _, _) = New(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"range\":\"Last6Months\",\"borrows\":null,\"overdueBooks\":{\"current\":0,\"previous\":0},\"fineRevenue\":{\"current\":0,\"previous\":0},\"borrowReturnTrend\":[],\"topBooks\":[],\"overdueLoans\":[],\"fineRevenueTrend\":[]}",
                Encoding.UTF8,
                "application/json")
        });
        Eq(ApiReportService.InvalidResponseMessage, Await(bad.GetReportAsync(ReportPeriod.Last6Months)).Message,
            "thiếu trường bắt buộc → báo lỗi rõ ràng");

        var (s401, _, l401) = New(_ => Json(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "Hết phiên." }));
        Check(!Await(s401.GetReportAsync(ReportPeriod.Last6Months)).Success && l401.Contains("signed-out"), "401 → đăng xuất");

        var (s403, _, l403) = New(_ => Json(HttpStatusCode.Forbidden, new ApiError { Status = 403, Message = "Không có quyền." }));
        Check(!Await(s403.GetReportAsync(ReportPeriod.Last6Months)).Success && !l403.Contains("signed-out"), "403 sai vai trò → giữ phiên");

        var (locked, _, lockLog) = New(_ => Json(HttpStatusCode.Forbidden, new ApiError
        {
            Status = 403, Message = "Khóa.", Code = ApiErrorCodes.AccountLocked
        }));
        var lockedResult = Await(locked.GetReportAsync(ReportPeriod.Last6Months));
        Check(!lockedResult.Success && lockedResult.ErrorCode == ApiErrorCodes.AccountLocked && lockLog.Contains("signed-out"),
            "403 ACCOUNT_LOCKED → đăng xuất");

        var (s500, _, _) = New(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("err") });
        Eq(ApiFailure.ServerMessage, Await(s500.GetReportAsync(ReportPeriod.Last6Months)).Message, "500 → ServerMessage");

        var (sNet, _, _) = New(_ => throw new HttpRequestException("down"));
        Eq(ApiFailure.NetworkMessage, Await(sNet.GetReportAsync(ReportPeriod.Last6Months)).Message, "mất mạng → NetworkMessage");

        var fields = new Dictionary<string, string[]> { ["Range"] = ["Kỳ báo cáo không hợp lệ."] };
        var (s400, _, _) = New(_ => Json(HttpStatusCode.BadRequest, new ApiError
        {
            Status = 400, Code = ApiErrorCodes.ValidationFailed, Message = "Dữ liệu không hợp lệ.", FieldErrors = fields
        }));
        var r400 = Await(s400.GetReportAsync(ReportPeriod.Last6Months));
        Check(!r400.Success && r400.FieldErrors is not null && r400.FieldErrors.ContainsKey("Range"),
            "400 VALIDATION_FAILED giữ FieldErrors");

        var (sTimeout, _, _) = New(_ => throw new TaskCanceledException("timeout"));
        Eq(ApiFailure.TimeoutMessage, Await(sTimeout.GetReportAsync(ReportPeriod.Last6Months)).Message, "timeout → TimeoutMessage");

        var (sMissingReq, _, _) = New(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        });
        Eq(ApiFailure.UnexpectedMessage, Await(sMissingReq.GetReportAsync(ReportPeriod.Last6Months)).Message,
            "JSON thiếu trường required ({}) → UnexpectedMessage");

        var (sDecimal, _, _) = New(_ => Json(HttpStatusCode.OK, new ReportSummaryDto
        {
            Range = ReportRange.Last3Months,
            Borrows = new KpiDto { Current = 12.5m, Previous = 10m },
            OverdueBooks = new KpiDto { Current = 0m, Previous = 0m },
            FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
            BorrowReturnTrend = [],
            TopBooks = [],
            OverdueLoans = [],
            FineRevenueTrend = []
        }));
        Eq(ApiReportService.InvalidResponseMessage, Await(sDecimal.GetReportAsync(ReportPeriod.Last3Months)).Message,
            "Borrows.Current không phải số nguyên → InvalidResponseMessage");

        var (sBadMonth, _, _) = New(_ => Json(HttpStatusCode.OK, new ReportSummaryDto
        {
            Range = ReportRange.Last3Months,
            Borrows = new KpiDto { Current = 1m, Previous = 0m },
            OverdueBooks = new KpiDto { Current = 0m, Previous = 0m },
            FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
            BorrowReturnTrend = [new MonthlyTrendPointDto { Year = 2026, Month = 13, BorrowedCount = 1, ReturnedCount = 1 }],
            TopBooks = [],
            OverdueLoans = [],
            FineRevenueTrend = []
        }));
        Eq(ApiReportService.InvalidResponseMessage, Await(sBadMonth.GetReportAsync(ReportPeriod.Last3Months)).Message,
            "Month = 13 → InvalidResponseMessage");
    }

    private static void AdminOverviewMappingAndRoleCounts()
    {
        Group("BE-307 · GetAdminOverviewAsync đọc GET /api/dashboard và đếm theo vai trò");

        var (svc, stub, _) = New(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/dashboard")
            {
                return Json(HttpStatusCode.OK, new DashboardDto
                {
                    Role = ContractRole.Admin,
                    Admin = new AdminDashboardDto
                    {
                        UserCount = 12,
                        LockedUserCount = 2,
                        FinesCollectedThisMonth = 45_000m,
                        BorrowsThisMonth = 9,
                        MonthlyTrend =
                        [
                            new MonthlyTrendPointDto { Year = 2026, Month = 5, BorrowedCount = 7, ReturnedCount = 4 },
                            new MonthlyTrendPointDto { Year = 2026, Month = 6, BorrowedCount = 9, ReturnedCount = 6 }
                        ],
                        RecentActivity =
                        [
                            new AuditLogDto
                            {
                                AuditId = 31,
                                UserCode = "AD0001",
                                UserName = "Quản trị",
                                Action = "Đổi cấu hình",
                                TargetType = "SystemConfig",
                                TargetId = "Business",
                                Detail = "{\"note\":\"Cập nhật hạn mượn\"}",
                                CreatedAt = new DateTimeOffset(2026, 6, 15, 2, 0, 0, TimeSpan.Zero)
                            }
                        ]
                    }
                });
            }

            if (path == "/api/admin/users?page=1&pageSize=1&role=Reader") return Json(HttpStatusCode.OK, EmptyUserPage(9));
            if (path == "/api/admin/users?page=1&pageSize=1&role=Librarian") return Json(HttpStatusCode.OK, EmptyUserPage(2));
            if (path == "/api/admin/users?page=1&pageSize=1&role=Admin") return Json(HttpStatusCode.OK, EmptyUserPage(1));
            return Json(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Not found" });
        });

        var res = Await(svc.GetAdminOverviewAsync());
        Check(res.Success, "GetAdminOverviewAsync thành công");
        Eq(4, stub.Paths.Count, "gọi GET /api/dashboard rồi 3 request đếm vai trò");

        var ov = res.Value!;
        Eq(12, ov.TotalUsers, "UserCount");
        Eq(2, ov.LockedUsers, "LockedUserCount");
        Eq(9, ov.Readers, "số độc giả");
        Eq(2, ov.Librarians, "số thủ thư");
        Eq(1, ov.Admins, "số quản trị");
        Eq(45_000m, ov.FinesThisMonth, "phạt thu tháng này");
        Eq(9, ov.BorrowedThisMonth, "lượt mượn tháng này");
        Eq(2, ov.Months.Count, "xu hướng 2 tháng");
        Eq(1, ov.Recent.Count, "nhật ký gần đây");
        Eq("Đổi cấu hình", ov.Recent[0].Action, "ánh xạ AuditLog qua ApiAuditLogService");
    }

    private static void AdminOverviewErrors()
    {
        Group("BE-307 · Lỗi GetAdminOverviewAsync");

        var (missingAdmin, stubMissing, _) = New(_ => Json(HttpStatusCode.OK, new DashboardDto
        {
            Role = ContractRole.Reader,
            Admin = null
        }));
        var invalid = Await(missingAdmin.GetAdminOverviewAsync());
        Check(!invalid.Success && invalid.Message == ApiReportService.InvalidResponseMessage && stubMissing.Paths.Count == 1,
            "thiếu nhánh Admin → dừng ngay, không gọi /api/admin/users");

        var (roleFail, _, _) = New(req => req.RequestUri!.PathAndQuery == "/api/dashboard"
            ? Json(HttpStatusCode.OK, new DashboardDto
            {
                Role = ContractRole.Admin,
                Admin = new AdminDashboardDto
                {
                    UserCount = 1,
                    LockedUserCount = 0,
                    FinesCollectedThisMonth = 0m,
                    BorrowsThisMonth = 0,
                    MonthlyTrend = [],
                    RecentActivity = []
                }
            })
            : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Eq(ApiFailure.ServerMessage, Await(roleFail.GetAdminOverviewAsync()).Message,
            "lỗi ở request đếm vai trò → báo lỗi chung");

        var (s401, _, l401) = New(_ => Json(HttpStatusCode.Unauthorized, new ApiError { Status = 401, Message = "Hết phiên." }));
        Check(!Await(s401.GetAdminOverviewAsync()).Success && l401.Contains("signed-out"), "401 → đăng xuất");
    }

    private static void ViewModelsAndFlag()
    {
        Group("BE-307 · ReportsViewModel, AdminDashboardViewModel và cờ Api:UseReports");

        var (svc, _, _) = New(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path.StartsWith("/api/reports/summary", StringComparison.Ordinal))
            {
                if (path.Contains("range=ThisYear", StringComparison.Ordinal))
                {
                    return Json(HttpStatusCode.OK, new ReportSummaryDto
                    {
                        Range = ReportRange.ThisYear,
                        Borrows = new KpiDto { Current = 0m, Previous = 0m },
                        OverdueBooks = new KpiDto { Current = 0m, Previous = 0m },
                        FineRevenue = new KpiDto { Current = 0m, Previous = 0m },
                        BorrowReturnTrend = [],
                        TopBooks = [],
                        OverdueLoans = [],
                        FineRevenueTrend = []
                    });
                }

                return Json(HttpStatusCode.OK, SampleSummary(ReportRange.Last6Months));
            }

            if (path == "/api/dashboard")
            {
                return Json(HttpStatusCode.OK, new DashboardDto
                {
                    Role = ContractRole.Admin,
                    Admin = new AdminDashboardDto
                    {
                        UserCount = 6,
                        LockedUserCount = 1,
                        FinesCollectedThisMonth = 25_000m,
                        BorrowsThisMonth = 8,
                        MonthlyTrend = [new MonthlyTrendPointDto { Year = 2026, Month = 6, BorrowedCount = 8, ReturnedCount = 3 }],
                        RecentActivity = []
                    }
                });
            }

            if (path.Contains("role=Reader")) return Json(HttpStatusCode.OK, EmptyUserPage(4));
            if (path.Contains("role=Librarian")) return Json(HttpStatusCode.OK, EmptyUserPage(1));
            return Json(HttpStatusCode.OK, EmptyUserPage(1));
        });

        var reportVm = new ReportsViewModel(svc, new CsvReportExportService(), new Phase7VmTests.FakeFiles(), new Phase7VmTests.FakeToasts());
        Phase7VmTests.WaitIdle(() => reportVm.IsLoading);
        Check(!reportVm.HasError && reportVm.BorrowedText == "21" && reportVm.TopBooks.Count == 2 && reportVm.Overdue.Count == 2,
            "ReportsViewModel nạp đúng số liệu từ ApiReportService");

        reportVm.SelectedPeriod = reportVm.Periods.First(p => p.Value == ReportPeriod.ThisYear);
        Phase7VmTests.WaitIdle(() => reportVm.IsLoading);
        Check(!reportVm.HasError && reportVm.BorrowedText == "0" && !reportVm.HasTopBooks && !reportVm.HasOverdue,
            "ReportsViewModel đổi sang kỳ rỗng ThisYear → KPI = 0, HasTopBooks = false, HasOverdue = false");

        var session = new DemoSessionContext();
        session.SignIn(new AuthenticatedUser("1", "Nguyễn Admin", "admin@libero.vn", UiRole.Admin));
        var adminVm = new AdminDashboardViewModel(svc, session, new Phase7VmTests.FakeNav());
        Phase7VmTests.WaitIdle(() => adminVm.IsLoading);
        Check(!adminVm.HasError && adminVm.UsersText == "6" && adminVm.BorrowedText == "8",
            "AdminDashboardViewModel nạp đúng tổng quan từ ApiReportService");
        Check(adminVm.UsersDetail.Contains("4 độc giả · 1 thủ thư · 1 quản trị"),
            "AdminDashboardViewModel hiển thị đúng chi tiết theo vai trò");

        var off = ServiceSelector.Pick<IReportService>("Reports", useApi: false, () => new MockReportService(), () => svc);
        var on = ServiceSelector.Pick<IReportService>("Reports", useApi: true, () => new MockReportService(), () => svc);
        Check(off is MockReportService && on is ApiReportService, "cờ tắt → MockReportService, cờ bật → ApiReportService");
    }
}

