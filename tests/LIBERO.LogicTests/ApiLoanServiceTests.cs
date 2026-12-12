using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Dashboard;
using LIBERO.Contracts.Loans;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using LIBERO.Services.Time;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Reader;
using static LIBERO.LogicTests.T;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookCopyDto = LIBERO.Contracts.Books.BookCopyDto;
using BookDetailDto = LIBERO.Contracts.Books.BookDetailDto;
using BookLookupResultDto = LIBERO.Contracts.Books.BookLookupResultDto;
using BookSummaryDto = LIBERO.Contracts.Books.BookSummaryDto;
using ReservationDto = LIBERO.Contracts.Reservations.ReservationDto;
using ContractCopyCondition = LIBERO.Contracts.Books.CopyCondition;
using ContractCopyStatus = LIBERO.Contracts.Books.CopyStatus;
using ContractFineStatus = LIBERO.Contracts.Loans.FineStatus;
using ContractFineType = LIBERO.Contracts.Loans.FineType;
using ContractLoanStatus = LIBERO.Contracts.Loans.LoanStatus;
using ContractPagedFines = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Loans.FineDto>;
using ContractPagedLoans = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Loans.LoanDto>;
using ContractReturnCondition = LIBERO.Contracts.Loans.ReturnCondition;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using UiLoanStatus = LIBERO.Models.LoanStatus;
using UiReturnCondition = LIBERO.Models.ReturnCondition;
using UiRole = LIBERO.Models.UserRole;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-302 (phần 1 &amp; phần 2): adapter <see cref="ApiLoanService"/> cho WPF (CONTRACT_MAPPING #32–#38).
/// Kiểm ánh xạ DTO → model UI, id <c>int</c> ↔ <c>string</c>, mã lỗi 400/401/403/404/409/500/mất mạng và cờ Api:UseLoans.
/// </summary>
public static class ApiLoanServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        EligibilityMapping();
        EligibilityBusinessOutcomes();
        EligibilityRealFailures();
        ScanCopy();
        CreateLoansHappyPath();
        CreateLoansClientValidation();
        CreateLoansErrors();
        FindActiveLoanMappingAndErrors();
        ReturnBookMappingAndErrors();
        RenewMappingAndErrors();
        GetLoansAndFinesMappingAndErrors();
        GetRenewalChecksMappingAndErrors();
        CollectFinesMappingAndErrors();
        GetSummaryAsyncMappingErrorsAndDashboardVm();
        FeatureFlagSelection();
        ManageBooksInUseCopiesUsesBorrowedAndReservedOnly();
        BorrowDeskUnpaidFinesShowsCollectDebtButtonAndUnlocks();
        BorrowDeskUsesServerMaxLoans();
        MyLoansSplitsMultipleFinesPerLoan();
        ScreensUseServerValuesAndInjectedClock();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string PathAndQuery, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body));
            return respond(request);
        }
    }

    private sealed class RecordingFailureHandler : IApiFailureHandler
    {
        public List<ApiFailure> Failures { get; } = [];
        public void Handle(ApiFailure failure) => Failures.Add(failure);
    }

    private static (ApiLoanService Service, StubHandler Stub, RecordingFailureHandler Failures) Create(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var stub = new StubHandler(respond);
        var failures = new RecordingFailureHandler();
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, new InMemoryTokenStore(), failures, stub);
        return (new ApiLoanService(client, new ApiBookService(client)), stub, failures);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Err(HttpStatusCode status, string? code, string message,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        => Json(status, new ApiError { Status = (int)status, Code = code, Message = message, FieldErrors = fieldErrors });

    private static ReaderEligibilityDto Eligibility() => new()
    {
        UserCode = "RD0001", FullName = "Nguyễn Văn An", ActiveLoanCount = 2, MaxLoans = 5, UnpaidFineAmount = 0m
    };

    private static BookLookupResultDto Lookup(int copyId, string barcode, int bookId = 42, ContractCopyStatus status = ContractCopyStatus.Available,
        ContractCopyCondition condition = ContractCopyCondition.Good) => new()
    {
        Book = new BookDetailDto
        {
            BookId = bookId, Title = $"Sách {bookId}", Isbn = "9786040001011", AuthorId = 1, AuthorName = "Tác giả", CategoryId = 1,
            CategoryName = "CNTT", TotalCopies = 3, AvailableCopies = 2, AvailabilityStatus = BookAvailabilityStatus.Available,
            RatingAverage = 4m, Price = 100_000m, IsActive = true
        },
        Copy = new BookCopyDto { BookCopyId = copyId, BookId = bookId, Barcode = barcode, ConditionStatus = condition, Status = status }
    };

    private static LoanDto SampleLoan(int id, string barcode, int bookId, ContractLoanStatus status = ContractLoanStatus.Borrowed)
    {
        var borrowed = new DateTimeOffset(2026, 12, 8, 3, 0, 0, TimeSpan.Zero);
        return new LoanDto
        {
            LoanId = id, LoanCode = $"TX-{id:D4}", ReaderUserCode = "RD0001", ReaderName = "Nguyễn Văn An", BookCopyId = id * 10,
            Barcode = barcode, BookId = bookId, BookTitle = $"Sách {bookId}", Isbn = "9786040001011",
            CoverImageUrl = "https://cdn.example.com/c.png", BorrowDate = borrowed, DueDate = borrowed.AddDays(14), RenewCount = 0,
            Status = status, OverdueDays = 0, FineAmount = 0m, CanRenew = true
        };
    }

    /// <summary>Máy chủ giả đủ cho luồng mượn: tra mã vạch, kiểm tra thẻ và lập phiếu.</summary>
    private static Func<HttpRequestMessage, HttpResponseMessage> Server(
        Func<HttpRequestMessage, HttpResponseMessage>? onPostLoans = null)
        => req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path.StartsWith("/api/books/lookup?barcode=", StringComparison.Ordinal))
            {
                return Uri.UnescapeDataString(path["/api/books/lookup?barcode=".Length..]) switch
                {
                    "LB-1" => Json(HttpStatusCode.OK, Lookup(11, "LB-1", 42)),
                    "LB-2" => Json(HttpStatusCode.OK, Lookup(12, "LB-2", 43)),
                    "LB-RESERVED" => Json(HttpStatusCode.OK, Lookup(13, "LB-RESERVED", 44, ContractCopyStatus.Reserved)),
                    "LB-BORROWED" => Json(HttpStatusCode.OK, Lookup(14, "LB-BORROWED", 45, ContractCopyStatus.Borrowed)),
                    "LB-WITHDRAWN" => Json(HttpStatusCode.OK, Lookup(15, "LB-WITHDRAWN", 46, ContractCopyStatus.Withdrawn, ContractCopyCondition.Lost)),
                    _ => Err(HttpStatusCode.NotFound, null, "Không tìm thấy bản sao.")
                };
            }

            if (req.Method == HttpMethod.Post && path == "/api/loans")
            {
                return onPostLoans?.Invoke(req) ?? Json(HttpStatusCode.Created, new CreateLoansResponse
                {
                    Loans = [SampleLoan(7, "LB-1", 42), SampleLoan(8, "LB-2", 43)]
                });
            }

            return Err(HttpStatusCode.NotFound, null, "Không có route giả.");
        };

    // ===== #32 =====

    private static void EligibilityMapping()
    {
        Group("FE-302 · GetBorrowEligibilityAsync: ánh xạ ReaderEligibilityDto → BorrowEligibility");

        var (svc, stub, _) = Create(_ => Json(HttpStatusCode.OK, Eligibility()));
        var res = Await(svc.GetBorrowEligibilityAsync(" RD 0001/x "));

        Check(res.Success && res.Value is { IsEligible: true, Reason: null }, "200 → đủ điều kiện");
        Eq("RD0001", res.Value!.Member!.Id, "Member.Id là mã thẻ (các lệnh sau dùng lại đúng giá trị này)");
        Eq("Nguyễn Văn An", res.Value.Member!.FullName, "Member.FullName");
        Eq(2, res.Value.ActiveLoans, "ActiveLoans ← ActiveLoanCount");
        Eq(0m, res.Value.UnpaidFines, "UnpaidFines ← UnpaidFineAmount");
        Eq("/api/readers/RD%200001%2Fx/eligibility", stub.Requests.Single().PathAndQuery, "mã thẻ được thoát ký tự trong route (đã Trim)");
        Eq(HttpMethod.Get, stub.Requests.Single().Method, "dùng GET");

        var (blank, blankStub, _) = Create(_ => Json(HttpStatusCode.OK, Eligibility()));
        var blankRes = Await(blank.GetBorrowEligibilityAsync("   "));
        Check(!blankRes.Success && blankStub.Requests.Count == 0, "mã thẻ trống → Fail, không gọi HTTP");
    }

    private static void EligibilityBusinessOutcomes()
    {
        Group("FE-302 · Kiểm tra thẻ: 409 (BR-07) và 404 là kết quả nghiệp vụ 'không đủ điều kiện', không phải lỗi tải (D-04)");

        foreach (var code in new[]
                 {
                     ApiErrorCodes.AccountLocked, ApiErrorCodes.ReaderHasUnpaidFines,
                     ApiErrorCodes.ReaderHasOverdueLoans, ApiErrorCodes.LoanLimitExceeded
                 })
        {
            var (svc, _, _) = Create(_ => Err(HttpStatusCode.Conflict, code, $"Lý do {code}"));
            var res = Await(svc.GetBorrowEligibilityAsync("RD0001"));
            Check(res.Success && res.Value is { IsEligible: false, Member: null } && res.Value.Reason == $"Lý do {code}" && res.ErrorCode == code,
                $"409 {code} → Ok(IsEligible=false) mang Reason và ErrorCode");
        }

        var (notFound, _, _) = Create(_ => Err(HttpStatusCode.NotFound, null, "Không tìm thấy tài khoản."));
        var nf = Await(notFound.GetBorrowEligibilityAsync("KHONG-CO"));
        Check(nf.Success && nf.Value is { IsEligible: false } && nf.Value.Reason == "Không tìm thấy tài khoản.", "404 → không đủ điều kiện kèm lý do");
    }

    private static void EligibilityRealFailures()
    {
        Group("FE-302 · Kiểm tra thẻ: 400/401/403/500/mất mạng là lỗi thật (Fail), không được hiểu thành 'không đủ điều kiện'");

        var (bad, _, _) = Create(_ => Err(HttpStatusCode.BadRequest, ApiErrorCodes.ValidationFailed, "Dữ liệu không hợp lệ",
            new Dictionary<string, string[]> { ["Code"] = ["Mã thẻ tối đa 20 ký tự."] }));
        var r400 = Await(bad.GetBorrowEligibilityAsync("X"));
        Check(!r400.Success && r400.FieldErrors is not null && r400.FieldErrors.ContainsKey("Code"), "400 giữ FieldErrors.Code");

        var (unauth, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "Chưa đăng nhập"));
        var r401 = Await(unauth.GetBorrowEligibilityAsync("RD0001"));
        Check(!r401.Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Fail và báo Unauthorized (về đăng nhập)");

        var (forbid, _, f403) = Create(_ => Err(HttpStatusCode.Forbidden, null, "Không đủ quyền"));
        var r403 = Await(forbid.GetBorrowEligibilityAsync("RD0001"));
        Check(!r403.Success && f403.Failures.Single().Kind == ApiFailureKind.Forbidden, "403 → Fail và báo Forbidden");

        var (locked, _, fLock) = Create(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Tài khoản bị khóa"));
        var rLock = Await(locked.GetBorrowEligibilityAsync("RD0001"));
        Check(!rLock.Success && rLock.ErrorCode == ApiErrorCodes.AccountLocked && fLock.Failures.Single().Kind == ApiFailureKind.AccountLocked,
            "403 ACCOUNT_LOCKED (của thủ thư) → Fail và báo AccountLocked (đăng xuất)");

        var (server, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var r500 = Await(server.GetBorrowEligibilityAsync("RD0001"));
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "500 → Fail với thông báo máy chủ chung");

        var (net, _, _) = Create(_ => throw new HttpRequestException("down"));
        var rNet = Await(net.GetBorrowEligibilityAsync("RD0001"));
        Check(!rNet.Success && rNet.Message == ApiFailure.NetworkMessage, "mất mạng → Fail với NetworkMessage");
    }

    // ===== Quét bản sao =====

    private static void ScanCopy()
    {
        Group("FE-302 · ScanCopyForBorrowAsync: tra mã vạch bản sao và chặn bản không mượn được");

        var (svc, stub, _) = Create(Server());

        var ok = Await(svc.ScanCopyForBorrowAsync("RD0001", " LB-1 "));
        Check(ok.Success && ok.Value!.Barcode == "LB-1" && ok.Value.Book.Id == "42", "bản Available → ScannedCopy với đầu sách");
        Eq("/api/books/lookup?barcode=LB-1", stub.Requests.Last().PathAndQuery, "gọi lookup theo barcode đã Trim");

        var reserved = Await(svc.ScanCopyForBorrowAsync("RD0001", "LB-RESERVED"));
        Check(reserved.Success && reserved.Value!.Copy.Status == CopyStatus.Reserved,
            "bản Reserved được để qua (BR-13: chủ đơn chỉ máy chủ biết, kiểm lúc lập phiếu)");

        var borrowed = Await(svc.ScanCopyForBorrowAsync("RD0001", "LB-BORROWED"));
        Check(!borrowed.Success && borrowed.Message!.Contains("đang được độc giả khác mượn"), "bản Borrowed → Fail");

        var withdrawn = Await(svc.ScanCopyForBorrowAsync("RD0001", "LB-WITHDRAWN"));
        Check(!withdrawn.Success && withdrawn.Message!.Contains("đã mất"), "bản Withdrawn/Lost → Fail, nêu 'đã mất'");

        var missing = Await(svc.ScanCopyForBorrowAsync("RD0001", "LB-KHONG-CO"));
        Check(!missing.Success && missing.Message == "Không tìm thấy bản sao với mã vạch này.", "mã không có → Fail");

        var isbn = Await(svc.ScanCopyForBorrowAsync("RD0001", "978-604-0-00101-1"));
        Check(!isbn.Success && isbn.Message!.StartsWith("Đây là ISBN"), "mã giống ISBN không có bản sao → báo là mã đầu sách (BR-19)");

        var blank = Await(svc.ScanCopyForBorrowAsync("RD0001", "  "));
        Check(!blank.Success, "mã trống → Fail");

        var (net, _, _) = Create(_ => throw new HttpRequestException("down"));
        var rNet = Await(net.ScanCopyForBorrowAsync("RD0001", "LB-1"));
        Check(!rNet.Success && rNet.Message == ApiFailure.NetworkMessage, "mất mạng → Fail, không nói 'không tìm thấy'");
    }

    // ===== #33 =====

    private static void CreateLoansHappyPath()
    {
        Group("FE-302 · CreateLoansAsync: mã vạch → id bản sao, POST /api/loans, CreateLoansResponse → Loan");

        var (svc, stub, _) = Create(Server());
        var res = Await(svc.CreateLoansAsync("RD0001", ["LB-2", "LB-1"]));

        Check(res.Success && res.Value!.Count == 2, "201 → hai phiếu");
        var post = stub.Requests.Single(r => r.Method == HttpMethod.Post);
        Eq("/api/loans", post.PathAndQuery, "POST /api/loans");
        using var body = JsonDocument.Parse(post.Body);
        Eq("RD0001", body.RootElement.GetProperty("userCode").GetString(), "body.userCode");
        Eq("12,11", string.Join(',', body.RootElement.GetProperty("bookCopyIds").EnumerateArray().Select(e => e.GetInt32())),
            "body.bookCopyIds là id bản sao theo đúng thứ tự mã vạch");

        var first = res.Value![0];
        Eq("7", first.Id, "Loan.Id = LoanId dạng chuỗi (id số của API, để trả/gia hạn dùng lại)");
        Eq("42", first.BookId, "Loan.BookId");
        Eq("RD0001", first.BorrowerId, "Loan.BorrowerId = mã thẻ");
        Eq("Nguyễn Văn An", first.BorrowerName, "Loan.BorrowerName");
        Eq("LB-1", first.CopyBarcode, "Loan.CopyBarcode");
        Eq(UiLoanStatus.Borrowing, first.Status, "Borrowed → Borrowing");
        Eq(0, first.RenewalCount, "RenewalCount");
        Eq(0m, first.Fine, "Fine ← FineAmount");
        Eq("9786040001011", first.Book!.Isbn, "Book.Isbn");
        Eq(first.BorrowDate.AddDays(14), first.DueDate, "DueDate = BorrowDate + 14 ngày (BR-02)");
        Check(res.Message!.StartsWith("Mượn sách thành công: 2 cuốn, hạn trả "), "thông báo nêu số cuốn và hạn trả");
    }

    private static void CreateLoansClientValidation()
    {
        Group("FE-302 · CreateLoansAsync: kiểm dữ liệu vào phía client, không gọi HTTP khi sai");

        var (svc, stub, _) = Create(Server());

        Check(!Await(svc.CreateLoansAsync("RD0001", [])).Success, "giỏ rỗng → Fail");
        Check(!Await(svc.CreateLoansAsync("RD0001", ["LB-1", "lb-1"])).Success, "mã vạch trùng (không phân biệt hoa/thường) → Fail");
        Check(!Await(svc.CreateLoansAsync("RD0001", ["LB-1", " "])).Success, "mã vạch trống → Fail");
        Check(!Await(svc.CreateLoansAsync("  ", ["LB-1"])).Success, "mã thẻ trống → Fail");
        Check(stub.Requests.Count == 0, "không có request nào tới máy chủ");

        var unknown = Await(svc.CreateLoansAsync("RD0001", ["LB-1", "LB-KHONG-CO"]));
        Check(!unknown.Success && unknown.Message == "Không tìm thấy bản sao với mã vạch LB-KHONG-CO.", "mã vạch không có → Fail nêu mã đó");
        Check(stub.Requests.All(r => r.Method == HttpMethod.Get), "chưa POST khi còn mã vạch không tra được");
    }

    private static void CreateLoansErrors()
    {
        Group("FE-302 · CreateLoansAsync: 400/401/403/404/409/500/mất mạng → kết quả cho UI");

        foreach (var code in new[]
                 {
                     ApiErrorCodes.LoanLimitExceeded, ApiErrorCodes.CopyNotAvailable, ApiErrorCodes.ReaderHasUnpaidFines,
                     ApiErrorCodes.AccountLocked, ApiErrorCodes.ConcurrencyConflict
                 })
        {
            var (svc, _, failures) = Create(Server(_ => Err(HttpStatusCode.Conflict, code, $"Lỗi {code}")));
            var res = Await(svc.CreateLoansAsync("RD0001", ["LB-1"]));
            Check(!res.Success && res.ErrorCode == code && res.Message == $"Lỗi {code}" && failures.Failures.Single().Kind == ApiFailureKind.Conflict,
                $"409 {code} giữ nguyên Code và Message");
        }

        var (bad, _, _) = Create(Server(_ => Err(HttpStatusCode.BadRequest, ApiErrorCodes.ValidationFailed, "Dữ liệu không hợp lệ",
            new Dictionary<string, string[]> { ["BookCopyIds"] = ["Phiếu mượn có bản sao trùng nhau."] })));
        var r400 = Await(bad.CreateLoansAsync("RD0001", ["LB-1"]));
        Check(!r400.Success && r400.FieldErrors is not null && r400.FieldErrors.ContainsKey("BookCopyIds"), "400 giữ FieldErrors.BookCopyIds");

        var (nf, _, _) = Create(Server(_ => Err(HttpStatusCode.NotFound, null, "Không tìm thấy tài khoản.")));
        var r404 = Await(nf.CreateLoansAsync("RD0001", ["LB-1"]));
        Check(!r404.Success && r404.Message == "Không tìm thấy tài khoản.", "404 → Fail giữ thông báo");

        var (unauth, _, f401) = Create(Server(_ => Err(HttpStatusCode.Unauthorized, null, "Chưa đăng nhập")));
        Check(!Await(unauth.CreateLoansAsync("RD0001", ["LB-1"])).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized,
            "401 → Fail và báo Unauthorized");

        var (forbid, _, f403) = Create(Server(_ => Err(HttpStatusCode.Forbidden, null, "Không đủ quyền")));
        Check(!Await(forbid.CreateLoansAsync("RD0001", ["LB-1"])).Success && f403.Failures.Single().Kind == ApiFailureKind.Forbidden,
            "403 → Fail và báo Forbidden");

        var (locked, _, fLock) = Create(Server(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Tài khoản bị khóa")));
        var rLock = Await(locked.CreateLoansAsync("RD0001", ["LB-1"]));
        Check(!rLock.Success && fLock.Failures.Single().Kind == ApiFailureKind.AccountLocked, "403 ACCOUNT_LOCKED → báo AccountLocked");

        var (server, _, _) = Create(Server(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        var r500 = Await(server.CreateLoansAsync("RD0001", ["LB-1"]));
        Check(!r500.Success && r500.Message == ApiFailure.ServerMessage, "500 → thông báo máy chủ chung");

        var (net, _, _) = Create(req => req.Method == HttpMethod.Post ? throw new HttpRequestException("down") : Server()(req));
        var rNet = Await(net.CreateLoansAsync("RD0001", ["LB-1"]));
        Check(!rNet.Success && rNet.Message == ApiFailure.NetworkMessage, "mất mạng khi POST → NetworkMessage");

        var (empty, _, _) = Create(Server(_ => Json(HttpStatusCode.Created, new CreateLoansResponse { Loans = [] })));
        Check(!Await(empty.CreateLoansAsync("RD0001", ["LB-1"])).Success, "201 nhưng không có phiếu nào → Fail, không báo thành công");
    }

    // ===== Refactor: màn hình dùng số liệu của máy chủ và đồng hồ inject, không đọc MockDataSeed.Now =====

    private sealed class FixedClock(DateTime now) : IClock
    {
        public DateTime Now { get; } = now;
    }

    private static void ScreensUseServerValuesAndInjectedClock()
    {
        Group("Refactor · Quầy trả dùng số ngày trễ / phạt tạm tính của máy chủ; quầy mượn tính hạn trả theo đồng hồ inject");

        var preview = new LoanReturnPreviewDto
        {
            Loan = new LoanDto
            {
                LoanId = 77, LoanCode = "TX-0077", ReaderUserCode = "RD0001", ReaderName = "Nguyễn Văn An",
                BookCopyId = 101, Barcode = "LB-000101", BookId = 42, BookTitle = "Lập trình C#", Isbn = "9786040001011",
                BorrowDate = new DateTimeOffset(2026, 11, 20, 2, 0, 0, TimeSpan.Zero),
                DueDate = new DateTimeOffset(2026, 12, 4, 2, 0, 0, TimeSpan.Zero),
                RenewCount = 0, Status = ContractLoanStatus.Overdue, OverdueDays = 6, FineAmount = 42_000m, CanRenew = false
            },
            BookPrice = 150_000m,
            CompensationAmount = 170_000m
        };
        var (svc, _, _) = Create(_ => Json(HttpStatusCode.OK, preview));

        var mapped = Await(svc.FindActiveLoanAsync("LB-000101")).Value!;
        Eq(6, mapped.OverdueDaysFromServer, "phiếu chưa trả từ API mang số ngày trễ của máy chủ");

        // Đồng hồ giả trước hạn trả: nếu màn hình tự tính theo đồng hồ thì sẽ ra 0 ngày, 0 ₫.
        var vm = new ReturnDeskViewModel(svc, new V.FakeDialogs(), new V.FakeToasts(), new FixedClock(new DateTime(2026, 10, 18, 9, 0, 0)));
        vm.ScanCode = "LB-000101";
        vm.ScanCommand.Execute(null);
        V.WaitFor(() => vm.HasSelection);
        Check(vm.LateLabel.Contains("6 ngày"), "Refactor: số ngày trễ lấy từ máy chủ (6), không tính theo đồng hồ của máy", vm.LateLabel);
        Check(vm.LateFineText.Contains("42.000") || vm.LateFineText.Contains("42,000"), "Refactor: phạt tạm tính lấy từ máy chủ (42.000 ₫)", vm.LateFineText);
        Check(vm.LateLabel.Contains("7.000") || vm.LateLabel.Contains("7,000"), "đơn giá hiển thị = phạt máy chủ / số ngày (7.000 ₫/ngày, FineRate hiện hành)", vm.LateLabel);

        var returned = ApiLoanService.Map(new LoanDto
        {
            LoanId = 77, LoanCode = "TX-0077", ReaderUserCode = "RD0001", ReaderName = "Nguyễn Văn An",
            BookCopyId = 101, Barcode = "LB-000101", BookId = 42, BookTitle = "Lập trình C#", Isbn = "9786040001011",
            BorrowDate = preview.Loan.BorrowDate, DueDate = preview.Loan.DueDate, ReturnDate = preview.Loan.DueDate.AddDays(6),
            RenewCount = 0, Status = ContractLoanStatus.Returned, OverdueDays = 6, FineAmount = 42_000m, CanRenew = false
        });
        Check(returned.OverdueDaysFromServer is null, "phiếu đã trả: không gắn số ngày trễ tạm tính (Fine là khoản đã ghi nhận)");

        var borrow = new BorrowDeskViewModel(new MockLoanService(), new V.FakeToasts(), new V.FakeDialogs(), new FixedClock(new DateTime(2026, 12, 10, 9, 0, 0)));
        Eq(new DateTime(2026, 12, 10).AddDays(LoanPolicy.LoanDays).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), borrow.DueDateText, "Refactor: hạn trả dự kiến = ngày của đồng hồ inject + LoanDays");

        var mockDefault = new BorrowDeskViewModel(new MockLoanService(), new V.FakeToasts(), new V.FakeDialogs());
        Eq(LIBERO.Data.Mock.MockDataSeed.Now.Date.AddDays(LoanPolicy.LoanDays).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), mockDefault.DueDateText,
            "không truyền đồng hồ: giữ đồng hồ mock (test và chế độ mock không đổi hành vi)");
    }

    // ===== #34 FindActiveLoanAsync =====

    private static void FindActiveLoanMappingAndErrors()
    {
        Group("FE-302 · FindActiveLoanAsync (#34): ánh xạ LoanReturnPreviewDto (gồm Book.Price) và ma trận lỗi");

        var previewDto = new LoanReturnPreviewDto
        {
            Loan = new LoanDto
            {
                LoanId = 55,
                LoanCode = "TX-0055",
                ReaderUserCode = "RD0001",
                ReaderName = "Nguyễn Văn An",
                BookCopyId = 101,
                Barcode = "LB-000101",
                BookId = 42,
                BookTitle = "Lập trình C#",
                Isbn = "9786040001011",
                BorrowDate = new DateTimeOffset(2026, 11, 20, 2, 0, 0, TimeSpan.Zero),
                DueDate = new DateTimeOffset(2026, 12, 4, 2, 0, 0, TimeSpan.Zero),
                RenewCount = 0,
                Status = ContractLoanStatus.Overdue,
                OverdueDays = 4,
                FineAmount = 20_000m,
                CanRenew = false
            },
            BookPrice = 150_000m,
            CompensationAmount = 170_000m
        };

        var (svc, stub, _) = Create(_ => Json(HttpStatusCode.OK, previewDto));
        var ok = Await(svc.FindActiveLoanAsync(" LB-000101 "));

        Check(ok.Success && ok.Value is not null, "200 → Ok(Loan)");
        Eq("/api/loans/by-barcode/LB-000101", stub.Requests.Single().PathAndQuery, "gọi GET /api/loans/by-barcode/{barcode}");
        Eq("55", ok.Value!.Id, "Loan.Id = LoanId dạng chuỗi");
        Eq("42", ok.Value.BookId, "Loan.BookId");
        Eq(UiLoanStatus.Overdue, ok.Value.Status, "Overdue → Overdue");
        Eq(20_000m, ok.Value.Fine, "Fine ← FineAmount (phạt tạm tính)");
        Eq(150_000m, ok.Value.Book!.Price, "Book.Price ← BookPrice (để tính đền bù khi trả hỏng/mất)");

        var (blank, blankStub, _) = Create(_ => Json(HttpStatusCode.OK, previewDto));
        Check(!Await(blank.FindActiveLoanAsync("   ")).Success && blankStub.Requests.Count == 0, "mã trống → Fail, không gọi HTTP");

        var (nfBarcode, _, _) = Create(_ => Err(HttpStatusCode.NotFound, null, "Không tìm thấy phiếu mượn."));
        var rNf = Await(nfBarcode.FindActiveLoanAsync("LB-KHONG-CO"));
        Check(!rNf.Success && rNf.Message == "Không tìm thấy phiếu mượn.", "404 barcode lạ → giữ thông báo server");

        var rIsbn = Await(nfBarcode.FindActiveLoanAsync("978-604-0-00101-1"));
        Check(!rIsbn.Success && rIsbn.Message!.StartsWith("Đây là ISBN"), "404 mã giống ISBN → hướng dẫn quét mã vạch bản sao");

        var (bad, _, _) = Create(_ => Err(HttpStatusCode.BadRequest, ApiErrorCodes.ValidationFailed, "Dữ liệu không hợp lệ",
            new Dictionary<string, string[]> { ["Barcode"] = ["Mã vạch bản sao tối đa 50 ký tự."] }));
        var r400 = Await(bad.FindActiveLoanAsync("X"));
        Check(!r400.Success && r400.FieldErrors is not null && r400.FieldErrors.ContainsKey("Barcode"), "400 giữ FieldErrors.Barcode");

        var (unauth, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "Hết phiên"));
        Check(!Await(unauth.FindActiveLoanAsync("LB-1")).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Unauthorized");

        var (forbid, _, f403) = Create(_ => Err(HttpStatusCode.Forbidden, null, "Không đủ quyền"));
        Check(!Await(forbid.FindActiveLoanAsync("LB-1")).Success && f403.Failures.Single().Kind == ApiFailureKind.Forbidden, "403 → Forbidden");

        var (locked, _, fLock) = Create(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Tài khoản bị khóa"));
        Check(!Await(locked.FindActiveLoanAsync("LB-1")).Success && fLock.Failures.Single().Kind == ApiFailureKind.AccountLocked, "403 ACCOUNT_LOCKED → AccountLocked");

        var (server, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(Await(server.FindActiveLoanAsync("LB-1")).Message == ApiFailure.ServerMessage, "500 → ServerMessage");

        var (net, _, _) = Create(_ => throw new HttpRequestException("down"));
        Check(Await(net.FindActiveLoanAsync("LB-1")).Message == ApiFailure.NetworkMessage, "mất mạng → NetworkMessage");
    }

    // ===== #35 ReturnBookAsync =====

    private static void ReturnBookMappingAndErrors()
    {
        Group("FE-302 · ReturnBookAsync (#35): ReturnLoanResponse → Loan + Fines + ma trận lỗi");

        var paidAt = new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero);
        var returnedDto = new LoanDto
        {
            LoanId = 55,
            LoanCode = "TX-0055",
            ReaderUserCode = "RD0001",
            ReaderName = "Nguyễn Văn An",
            BookCopyId = 101,
            Barcode = "LB-000101",
            BookId = 42,
            BookTitle = "Lập trình C#",
            Isbn = "9786040001011",
            BorrowDate = new DateTimeOffset(2026, 11, 20, 2, 0, 0, TimeSpan.Zero),
            DueDate = new DateTimeOffset(2026, 12, 4, 2, 0, 0, TimeSpan.Zero),
            ReturnDate = paidAt,
            RenewCount = 0,
            Status = ContractLoanStatus.Returned,
            ReturnCondition = ContractReturnCondition.Damaged,
            OverdueDays = 4,
            FineAmount = 140_000m,
            CanRenew = false
        };

        var (svc, stub, _) = Create(_ => Json(HttpStatusCode.OK, new ReturnLoanResponse
        {
            Loan = returnedDto,
            Fines =
            [
                new FineDto
                {
                    FineId = 1, LoanCode = "TX-0055", FineType = ContractFineType.Overdue, OverdueDays = 4,
                    Amount = 20_000m, Reason = "Quá hạn", Status = ContractFineStatus.Paid, CreatedAt = paidAt, PaidAt = paidAt
                },
                new FineDto
                {
                    FineId = 2, LoanCode = "TX-0055", FineType = ContractFineType.Damaged,
                    Amount = 120_000m, Reason = "Hỏng sách", Status = ContractFineStatus.Paid, CreatedAt = paidAt, PaidAt = paidAt
                }
            ]
        }));

        var paidRes = Await(svc.ReturnBookAsync("55", UiReturnCondition.Damaged, feeCollected: true));
        Check(paidRes.Success && paidRes.Value is not null, "200 trả hỏng có thu tiền → Ok");
        Eq("/api/loans/55/return", stub.Requests.Single().PathAndQuery, "POST /api/loans/55/return");
        using (var body = JsonDocument.Parse(stub.Requests.Single().Body))
        {
            Eq("Damaged", body.RootElement.GetProperty("condition").GetString(), "body.condition = Damaged");
            Check(body.RootElement.GetProperty("cashCollected").GetBoolean(), "body.cashCollected = true");
        }
        Eq(UiLoanStatus.Returned, paidRes.Value!.Status, "Returned");
        Eq(UiReturnCondition.Damaged, paidRes.Value.ReturnCondition, "ReturnCondition = Damaged");
        Check(paidRes.Value.IsFinePaid && paidRes.Value.FinePaidAt == paidAt.LocalDateTime, "Fines Paid → IsFinePaid = true, có FinePaidAt");
        Check(paidRes.Message!.Contains("140.000 ₫") && paidRes.Message.Contains("tiền mặt"), "thông báo nêu tổng thu 140.000 ₫ tiền mặt");

        var (unpaidSvc, _, _) = Create(_ => Json(HttpStatusCode.OK, new ReturnLoanResponse
        {
            Loan = returnedDto,
            Fines =
            [
                new FineDto
                {
                    FineId = 3, LoanCode = "TX-0055", FineType = ContractFineType.Overdue, OverdueDays = 4,
                    Amount = 20_000m, Reason = "Quá hạn", Status = ContractFineStatus.Unpaid, CreatedAt = paidAt
                }
            ]
        }));
        var unpaidRes = Await(unpaidSvc.ReturnBookAsync("55", UiReturnCondition.Good, feeCollected: false));
        Check(unpaidRes.Success && !unpaidRes.Value!.IsFinePaid && unpaidRes.Value.HasUnpaidRecordedFine,
            "Unpaid → IsFinePaid = false, HasUnpaidRecordedFine = true");
        Check(unpaidRes.Message!.Contains("chưa thu"), "thông báo ghi nhận nợ phạt");

        var (invalidIdSvc, invalidStub, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.OK));
        Check(!Await(invalidIdSvc.ReturnBookAsync("TX-0055", UiReturnCondition.Good, false)).Success && invalidStub.Requests.Count == 0,
            "loanId không phải số → Fail, không gọi HTTP");

        var (conflictSvc, _, f409) = Create(_ => Err(HttpStatusCode.Conflict, ApiErrorCodes.LoanAlreadyReturned, "Phiếu mượn này đã được trả."));
        var r409 = Await(conflictSvc.ReturnBookAsync("55", UiReturnCondition.Good, false));
        Check(!r409.Success && r409.ErrorCode == ApiErrorCodes.LoanAlreadyReturned && f409.Failures.Single().Kind == ApiFailureKind.Conflict,
            "409 LOAN_ALREADY_RETURNED → giữ Code và báo Conflict");

        var (badSvc, _, _) = Create(_ => Err(HttpStatusCode.BadRequest, ApiErrorCodes.ValidationFailed, "Lỗi",
            new Dictionary<string, string[]> { ["Condition"] = ["Tình trạng không hợp lệ."] }));
        Check(Await(badSvc.ReturnBookAsync("55", UiReturnCondition.Lost, false)).FieldErrors!.ContainsKey("Condition"), "400 giữ FieldErrors.Condition");

        var (nfSvc, _, _) = Create(_ => Err(HttpStatusCode.NotFound, null, "Không tìm thấy phiếu mượn."));
        Check(!Await(nfSvc.ReturnBookAsync("55", UiReturnCondition.Good, false)).Success, "404 → Fail");

        var (unauthSvc, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "Hết phiên"));
        Check(!Await(unauthSvc.ReturnBookAsync("55", UiReturnCondition.Good, false)).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Unauthorized");

        var (forbidSvc, _, f403) = Create(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Khóa"));
        Check(!Await(forbidSvc.ReturnBookAsync("55", UiReturnCondition.Good, false)).Success && f403.Failures.Single().Kind == ApiFailureKind.AccountLocked, "403 ACCOUNT_LOCKED → AccountLocked");

        var (serverSvc, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(Await(serverSvc.ReturnBookAsync("55", UiReturnCondition.Good, false)).Message == ApiFailure.ServerMessage, "500 → ServerMessage");

        var (netSvc, _, _) = Create(_ => throw new HttpRequestException("down"));
        Check(Await(netSvc.ReturnBookAsync("55", UiReturnCondition.Good, false)).Message == ApiFailure.NetworkMessage, "mất mạng → NetworkMessage");
    }

    // ===== #37 RenewAsync =====

    private static void RenewMappingAndErrors()
    {
        Group("FE-302 · RenewAsync (#37): POST /api/loans/{id}/renew và ma trận lỗi BR-03");

        var renewed = SampleLoan(9, "LB-1", 42);
        var (svc, stub, _) = Create(_ => Json(HttpStatusCode.OK, renewed));
        var ok = Await(svc.RenewAsync("9"));

        Check(ok.Success, "200 → Ok");
        Eq(HttpMethod.Post, stub.Requests.Single().Method, "dùng POST");
        Eq("/api/loans/9/renew", stub.Requests.Single().PathAndQuery, "POST /api/loans/9/renew");
        Eq(string.Empty, stub.Requests.Single().Body, "không gửi body");
        Check(ok.Message!.Contains(renewed.DueDate.LocalDateTime.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)), "thông báo có hạn trả mới");

        var (badId, badIdStub, _) = Create(_ => Json(HttpStatusCode.OK, renewed));
        Check(!Await(badId.RenewAsync("abc")).Success && badIdStub.Requests.Count == 0, "loanId sai → Fail, không gọi HTTP");

        foreach (var code in new[]
                 {
                     ApiErrorCodes.RenewalLimitReached, ApiErrorCodes.LoanOverdue,
                     ApiErrorCodes.ReaderHasUnpaidFines, ApiErrorCodes.BookReservedByOthers,
                     ApiErrorCodes.LoanAlreadyReturned
                 })
        {
            var (conflict, _, f409) = Create(_ => Err(HttpStatusCode.Conflict, code, $"Lỗi {code}"));
            var res = Await(conflict.RenewAsync("9"));
            Check(!res.Success && res.ErrorCode == code && res.Message == $"Lỗi {code}" && f409.Failures.Single().Kind == ApiFailureKind.Conflict,
                $"409 {code} giữ nguyên Code và Message");
        }

        var (unauth, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "401"));
        Check(!Await(unauth.RenewAsync("9")).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Unauthorized");

        var (forbid, _, f403) = Create(_ => Err(HttpStatusCode.Forbidden, null, "403"));
        Check(!Await(forbid.RenewAsync("9")).Success && f403.Failures.Single().Kind == ApiFailureKind.Forbidden, "403 → Forbidden");

        var (nf, _, _) = Create(_ => Err(HttpStatusCode.NotFound, null, "Không tìm thấy phiếu mượn."));
        Check(!Await(nf.RenewAsync("9")).Success, "404 → Fail");

        var (server, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(Await(server.RenewAsync("9")).Message == ApiFailure.ServerMessage, "500 → ServerMessage");

        var (net, _, _) = Create(_ => throw new HttpRequestException("down"));
        Check(Await(net.RenewAsync("9")).Message == ApiFailure.NetworkMessage, "mất mạng → NetworkMessage");
    }

    // ===== #36 & #38 GetLoansAsync =====

    private static void GetLoansAndFinesMappingAndErrors()
    {
        Group("FE-302 · GetLoansAsync (#36 + #38): phân trang /api/loans/mine, ghép /api/fines/mine và lọc");

        var paidTime = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        var activeLoan = SampleLoan(10, "LB-10", 42, ContractLoanStatus.Borrowed);
        var returnedPaid = new LoanDto
        {
            LoanId = 11, LoanCode = "TX-0011", ReaderUserCode = "RD0001", ReaderName = "Nguyễn Văn An",
            BookCopyId = 110, Barcode = "LB-11", BookId = 43, BookTitle = "Giải tích 1", Isbn = "9786040001028",
            BorrowDate = new DateTimeOffset(2026, 11, 1, 2, 0, 0, TimeSpan.Zero),
            DueDate = new DateTimeOffset(2026, 11, 15, 2, 0, 0, TimeSpan.Zero),
            ReturnDate = paidTime, RenewCount = 0, Status = ContractLoanStatus.Returned,
            ReturnCondition = ContractReturnCondition.Good, OverdueDays = 2, FineAmount = 10_000m, CanRenew = false
        };
        var returnedUnpaid = new LoanDto
        {
            LoanId = 12, LoanCode = "TX-0012", ReaderUserCode = "RD0001", ReaderName = "Nguyễn Văn An",
            BookCopyId = 120, Barcode = "LB-12", BookId = 44, BookTitle = "Vật lý đại cương", Isbn = "9786040001035",
            BorrowDate = new DateTimeOffset(2026, 11, 5, 2, 0, 0, TimeSpan.Zero),
            DueDate = new DateTimeOffset(2026, 11, 19, 2, 0, 0, TimeSpan.Zero),
            ReturnDate = paidTime, RenewCount = 0, Status = ContractLoanStatus.Returned,
            ReturnCondition = ContractReturnCondition.Damaged, OverdueDays = 0, FineAmount = 100_000m, CanRenew = false
        };

        var (svc, stub, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/loans/mine?page=1&pageSize=100")
                return Json(HttpStatusCode.OK, new ContractPagedLoans { Items = [activeLoan, returnedPaid], Page = 1, PageSize = 100, TotalCount = 3 });
            if (path == "/api/loans/mine?page=2&pageSize=100")
                return Json(HttpStatusCode.OK, new ContractPagedLoans { Items = [returnedUnpaid], Page = 2, PageSize = 100, TotalCount = 3 });
            if (path == "/api/fines/mine?page=1&pageSize=100")
                return Json(HttpStatusCode.OK, new ContractPagedFines
                {
                    Items =
                    [
                        new FineDto
                        {
                            FineId = 1, LoanCode = "TX-0011", FineType = ContractFineType.Overdue, OverdueDays = 2,
                            Amount = 10_000m, Reason = "Trễ", Status = ContractFineStatus.Paid, CreatedAt = paidTime, PaidAt = paidTime
                        },
                        new FineDto
                        {
                            FineId = 2, LoanCode = "TX-0012", FineType = ContractFineType.Damaged,
                            Amount = 100_000m, Reason = "Hỏng", Status = ContractFineStatus.Unpaid, CreatedAt = paidTime
                        }
                    ],
                    Page = 1, PageSize = 100, TotalCount = 2
                });
            return Err(HttpStatusCode.NotFound, null, "404");
        });

        var all = Await(svc.GetLoansAsync(new LoanQuery(PageSize: 10)));
        Check(all.Success && all.Value!.TotalCount == 3, "gộp 2 trang loans/mine → đủ 3 phiếu");
        var paidMapped = all.Value!.Items.Single(l => l.Id == "11");
        var unpaidMapped = all.Value.Items.Single(l => l.Id == "12");
        Check(paidMapped.IsFinePaid && paidMapped.FinePaidAt == paidTime.LocalDateTime, "TX-0011 có Fine Paid → IsFinePaid = true");
        Check(!unpaidMapped.IsFinePaid && unpaidMapped.HasUnpaidRecordedFine, "TX-0012 có Fine Unpaid → HasUnpaidRecordedFine = true");

        // Lọc từ khóa theo LoanCode (không dấu/hoa thường) và trạng thái
        var byCode = Await(svc.GetLoansAsync(new LoanQuery(Keyword: "tx-0012")));
        Eq(1, byCode.Value!.Items.Count, "lọc theo LoanCode khớp TX-0012");
        Eq("12", byCode.Value.Items[0].Id, "đúng phiếu 12");

        // Lọc đang mượn: gửi onlyActive=true và không cần gọi fines/mine
        stub.Requests.Clear();
        var (activeOnlySvc, activeStub, _) = Create(req =>
            req.RequestUri!.PathAndQuery == "/api/loans/mine?page=1&pageSize=100&onlyActive=true"
                ? Json(HttpStatusCode.OK, new ContractPagedLoans { Items = [activeLoan], Page = 1, PageSize = 100, TotalCount = 1 })
                : Err(HttpStatusCode.NotFound, null, "404"));
        var activeRes = Await(activeOnlySvc.GetLoansAsync(new LoanQuery(Status: UiLoanStatus.Borrowing)));
        Check(activeRes.Success && activeRes.Value!.Items.Count == 1, "Status=Borrowing → onlyActive=true");
        Eq(1, activeStub.Requests.Count, "chỉ gọi 1 request loans/mine, không gọi fines/mine");

        // Lỗi ở fines/mine phải Fail thật, không âm thầm coi là đã/chưa trả
        var (finesErrSvc, _, _) = Create(req =>
            req.RequestUri!.PathAndQuery.StartsWith("/api/loans/mine", StringComparison.Ordinal)
                ? Json(HttpStatusCode.OK, new ContractPagedLoans { Items = [returnedPaid], Page = 1, PageSize = 100, TotalCount = 1 })
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(!Await(finesErrSvc.GetLoansAsync(new LoanQuery())).Success, "fines/mine trả 500 → GetLoansAsync Fail");

        var (unauth, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "401"));
        Check(!Await(unauth.GetLoansAsync(new LoanQuery())).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 ở loans/mine → Unauthorized");

        var (net, _, _) = Create(_ => throw new HttpRequestException("down"));
        Check(Await(net.GetLoansAsync(new LoanQuery())).Message == ApiFailure.NetworkMessage, "mất mạng → NetworkMessage");
    }

    // ===== #36 GetRenewalChecksAsync =====

    private static void GetRenewalChecksMappingAndErrors()
    {
        Group("FE-302 · GetRenewalChecksAsync (#36): ánh xạ CanRenew sang từ điển ServiceResult");

        var lOk = SampleLoan(1, "LB-1", 10);
        var lMaxed = new LoanDto
        {
            LoanId = 2, LoanCode = "TX-0002", ReaderUserCode = "RD0001", ReaderName = "An", BookCopyId = 20, Barcode = "LB-2",
            BookId = 11, BookTitle = "Sách 2", Isbn = "9786040001012",
            BorrowDate = lOk.BorrowDate, DueDate = lOk.DueDate, RenewCount = 1,
            Status = ContractLoanStatus.Borrowed, OverdueDays = 0, FineAmount = 0m, CanRenew = false
        };
        var lOverdue = new LoanDto
        {
            LoanId = 3, LoanCode = "TX-0003", ReaderUserCode = "RD0001", ReaderName = "An", BookCopyId = 30, Barcode = "LB-3",
            BookId = 12, BookTitle = "Sách 3", Isbn = "9786040001013",
            BorrowDate = lOk.BorrowDate, DueDate = lOk.DueDate, RenewCount = 0,
            Status = ContractLoanStatus.Overdue, OverdueDays = 2, FineAmount = 10_000m, CanRenew = false
        };
        var lOtherBlocked = new LoanDto
        {
            LoanId = 4, LoanCode = "TX-0004", ReaderUserCode = "RD0001", ReaderName = "An", BookCopyId = 40, Barcode = "LB-4",
            BookId = 13, BookTitle = "Sách 4", Isbn = "9786040001014",
            BorrowDate = lOk.BorrowDate, DueDate = lOk.DueDate, RenewCount = 0,
            Status = ContractLoanStatus.Borrowed, OverdueDays = 0, FineAmount = 0m, CanRenew = false
        };

        var (svc, stub, _) = Create(_ => Json(HttpStatusCode.OK, new ContractPagedLoans
        {
            Items = [lOk, lMaxed, lOverdue, lOtherBlocked],
            Page = 1,
            PageSize = 100,
            TotalCount = 4
        }));

        var res = Await(svc.GetRenewalChecksAsync("RD0001"));
        Check(res.Success && res.Value!.Count == 4, "200 → 4 mục kiểm tra");
        Eq("/api/loans/mine?page=1&pageSize=100&onlyActive=true", stub.Requests.Single().PathAndQuery, "chỉ tải phiếu đang mở");
        Check(res.Value!["1"].Success, "CanRenew=true → Success");
        Check(!res.Value["2"].Success && res.Value["2"].Message!.Contains("1 lần"), "RenewCount=1 → lý do hết lượt");
        Check(!res.Value["3"].Success && res.Value["3"].Message!.Contains("quá hạn"), "Overdue → lý do quá hạn");
        Check(!res.Value["4"].Success && res.Value["4"].Message!.Contains("nợ phạt"), "lý do nợ phạt/đặt giữ");

        var (server, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(!Await(server.GetRenewalChecksAsync("RD0001")).Success, "500 → Fail");
    }

    // ===== #54, #55 CollectFinesAsync (FE-501) =====

    private static void CollectFinesMappingAndErrors()
    {
        Group("FE-501 · CollectFinesAsync (#54, #55): đọc GET /api/fines?userCode=...&status=Unpaid và PUT collect từng khoản");

        var (svcEmpty, stubEmpty, _) = Create(Server());
        Check(!Await(svcEmpty.CollectFinesAsync("   ")).Success, "mã thẻ trống → Fail trước khi gọi HTTP");
        Eq(0, stubEmpty.Requests.Count, "không gọi HTTP khi mã thẻ trống");

        // Không có khoản phạt nào
        var (noneSvc, noneStub, _) = Create(req =>
            req.RequestUri!.PathAndQuery == "/api/fines?userCode=RD0001&status=Unpaid&page=1&pageSize=100"
                ? Json(HttpStatusCode.OK, new ContractPagedFines { Items = [], Page = 1, PageSize = 100, TotalCount = 0 })
                : Err(HttpStatusCode.NotFound, null, "404"));
        var noneRes = Await(noneSvc.CollectFinesAsync("  RD0001  "));
        Check(!noneRes.Success, "không có nợ phạt → Fail");
        Eq(1, noneStub.Requests.Count, "chỉ gọi GET /api/fines, không gọi PUT");

        // Thu nhiều khoản qua nhiều trang
        var now = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        var fine1 = new FineDto
        {
            FineId = 10, LoanCode = "TX-2401", ReaderUserCode = "RD0001", ReaderName = "An",
            FineType = ContractFineType.Overdue, OverdueDays = 2, Amount = 10_000m,
            Reason = "Quá hạn", Status = ContractFineStatus.Unpaid, CreatedAt = now
        };
        var fine2 = new FineDto
        {
            FineId = 11, LoanCode = "TX-2402", ReaderUserCode = "RD0001", ReaderName = "An",
            FineType = ContractFineType.Damaged, Amount = 50_000m,
            Reason = "Hỏng sách", Status = ContractFineStatus.Unpaid, CreatedAt = now
        };

        var (multiSvc, multiStub, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (req.Method == HttpMethod.Get && path == "/api/fines?userCode=RD0001&status=Unpaid&page=1&pageSize=100")
                return Json(HttpStatusCode.OK, new ContractPagedFines { Items = [fine1], Page = 1, PageSize = 100, TotalCount = 2 });
            if (req.Method == HttpMethod.Get && path == "/api/fines?userCode=RD0001&status=Unpaid&page=2&pageSize=100")
                return Json(HttpStatusCode.OK, new ContractPagedFines { Items = [fine2], Page = 2, PageSize = 100, TotalCount = 2 });
            if (req.Method == HttpMethod.Put && path == "/api/fines/10/collect")
                return Json(HttpStatusCode.OK, new FineDto
                {
                    FineId = 10, LoanCode = "TX-2401", ReaderUserCode = "RD0001", ReaderName = "An",
                    FineType = ContractFineType.Overdue, OverdueDays = 2, Amount = 10_000m,
                    Reason = "Quá hạn", Status = ContractFineStatus.Paid, CreatedAt = now, PaidAt = now
                });
            if (req.Method == HttpMethod.Put && path == "/api/fines/11/collect")
                return Json(HttpStatusCode.OK, new FineDto
                {
                    FineId = 11, LoanCode = "TX-2402", ReaderUserCode = "RD0001", ReaderName = "An",
                    FineType = ContractFineType.Damaged, Amount = 50_000m,
                    Reason = "Hỏng sách", Status = ContractFineStatus.Paid, CreatedAt = now, PaidAt = now
                });
            return Err(HttpStatusCode.NotFound, null, "404");
        });

        var ok = Await(multiSvc.CollectFinesAsync("RD0001"));
        Check(ok.Success && ok.Value == 60_000m, "thu đủ 2 khoản qua 2 trang → tổng 60.000");
        Check(ok.Message!.Contains("60.000"), "thông báo có tổng tiền định dạng vi-VN");
        Eq(4, multiStub.Requests.Count, "2 GET + 2 PUT collect");

        // Review PR-27: 409 FINE_ALREADY_PAID nghĩa là khoản đó đã được thu (vd. ở quầy khác) — đúng trạng thái mong muốn,
        // nên bỏ qua khoản đó và thu tiếp, không dừng cả lượt. (Trước đây test này khẳng định trả Fail; đổi đặc tả.)
        var paidCollect = Json(HttpStatusCode.OK, new FineDto
        {
            FineId = 11, LoanCode = "TX-2402", ReaderUserCode = "RD0001", ReaderName = "An",
            FineType = ContractFineType.Damaged, Amount = 50_000m,
            Reason = "Hỏng sách", Status = ContractFineStatus.Paid, CreatedAt = now, PaidAt = now
        });
        HttpResponseMessage TwoFines(HttpRequestMessage req, Func<HttpResponseMessage> first, Func<HttpResponseMessage> second)
        {
            if (req.Method == HttpMethod.Get)
                return Json(HttpStatusCode.OK, new ContractPagedFines { Items = [fine1, fine2], Page = 1, PageSize = 100, TotalCount = 2 });
            return req.RequestUri!.AbsolutePath == "/api/fines/10/collect" ? first() : second();
        }

        var (conflictSvc, conflictStub, _) = Create(req => TwoFines(req,
            () => Err(HttpStatusCode.Conflict, ApiErrorCodes.FineAlreadyPaid, "Khoản phạt này đã được thanh toán."),
            () => paidCollect));
        var conflict = Await(conflictSvc.CollectFinesAsync("RD0001"));
        Check(conflict.Success && conflict.Value == 50_000m, "Review PR-27: 409 ở khoản 1 → bỏ qua, vẫn thu khoản 2 (50.000)");
        Eq(3, conflictStub.Requests.Count, "1 GET + 2 PUT (không dừng sau 409)");
        Check(conflict.Message!.Contains("50.000") && conflict.Message.Contains("đã được thu trước"), "thông báo nêu số tiền thu được và khoản đã thu trước đó");

        var (allPaidSvc, _, _) = Create(req => req.Method == HttpMethod.Get
            ? Json(HttpStatusCode.OK, new ContractPagedFines { Items = [fine1], Page = 1, PageSize = 100, TotalCount = 1 })
            : Err(HttpStatusCode.Conflict, ApiErrorCodes.FineAlreadyPaid, "Khoản phạt này đã được thanh toán."));
        var allPaid = Await(allPaidSvc.CollectFinesAsync("RD0001"));
        Check(allPaid.Success && allPaid.Value == 0m, "Review PR-27: mọi khoản đã được thu trước đó → thành công, thu 0 ₫ (màn hình tải lại điều kiện mượn)");

        // Review PR-27: lỗi giữa chừng sau khi đã thu một phần → báo rõ đã thu bao nhiêu, không báo chung "không thu được".
        var (partialSvc, _, _) = Create(req => TwoFines(req,
            () => Json(HttpStatusCode.OK, new FineDto
            {
                FineId = 10, LoanCode = "TX-2401", ReaderUserCode = "RD0001", ReaderName = "An",
                FineType = ContractFineType.Overdue, OverdueDays = 2, Amount = 10_000m,
                Reason = "Quá hạn", Status = ContractFineStatus.Paid, CreatedAt = now, PaidAt = now
            }),
            () => new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        var partial = Await(partialSvc.CollectFinesAsync("RD0001"));
        Check(!partial.Success, "lỗi ở khoản 2 → Fail");
        Check(partial.Message!.Contains("10.000") && partial.Message.Contains("1/2"),
            "Review PR-27: thông báo nêu đã thu 10.000 ₫ (1/2 khoản)", partial.Message);
        Check(partial.Message.Contains("thu lại"), "thông báo hướng dẫn bấm thu lại phần còn lại");

        // 401, 403, 500, mất mạng
        var (unauth, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "401"));
        Check(!Await(unauth.CollectFinesAsync("RD0001")).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Unauthorized");

        var (forbid, _, _) = Create(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Khóa"));
        Eq(ApiErrorCodes.AccountLocked, Await(forbid.CollectFinesAsync("RD0001")).ErrorCode, "403 ACCOUNT_LOCKED → ErrorCode");

        var (srvErr, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Check(!Await(srvErr.CollectFinesAsync("RD0001")).Success, "500 → Fail");

        var (netErr, _, _) = Create(_ => throw new HttpRequestException("down"));
        Eq(ApiFailure.NetworkMessage, Await(netErr.CollectFinesAsync("RD0001")).Message, "mất mạng → NetworkMessage");
    }

    // ===== #39 GetSummaryAsync (BE-307) =====

    private static void GetSummaryAsyncMappingErrorsAndDashboardVm()
    {
        Group("BE-307 · ApiLoanService.GetSummaryAsync gọi GET /api/dashboard");

        var dashboard = new DashboardDto
        {
            Role = ContractRole.Librarian,
            Librarian = new LibrarianDashboardDto
            {
                BorrowsToday = 7,
                ReturnsToday = 4,
                PendingReservationCount = 2,
                OverdueLoanCount = 3,
                PendingReservations = [],
                LowStockBooks =
                [
                    new BookSummaryDto
                    {
                        BookId = 10, Title = "Sách Sắp Hết", Isbn = "9786040001010", AuthorName = "Tác giả A",
                        CategoryName = "CNTT", PublishYear = 2024, TotalCopies = 4, AvailableCopies = 2,
                        AvailabilityStatus = BookAvailabilityStatus.Limited, RatingAverage = 4.5m
                    }
                ]
            }
        };

        var (svc, stub, _) = Create(req => req.RequestUri!.PathAndQuery == "/api/dashboard"
            ? Json(HttpStatusCode.OK, dashboard)
            : Err(HttpStatusCode.NotFound, null, "404"));

        var summary = Await(svc.GetSummaryAsync());
        Check(summary.Success && summary.Value is not null, "200 → LoanSummary thành công");
        Eq(7, summary.Value!.BorrowedToday, "BorrowsToday → BorrowedToday");
        Eq(4, summary.Value.ReturnedToday, "ReturnsToday → ReturnedToday");
        Eq(3, summary.Value.OverdueLoans, "OverdueLoanCount → OverdueLoans");
        Eq("/api/dashboard", stub.Requests.Single().PathAndQuery, "gọi GET /api/dashboard");

        // Sai vai trò hoặc thiếu nhánh Librarian → Fail rõ ràng
        var (wrongRole, _, _) = Create(_ => Json(HttpStatusCode.OK, new DashboardDto
        {
            Role = ContractRole.Reader,
            Reader = new ReaderDashboardDto
            {
                ActiveLoanCount = 1, MaxLoans = 5, ActiveReservationCount = 0, UnpaidFineAmount = 0m,
                DueSoonLoans = [], NewArrivals = []
            }
        }));
        Eq(ApiLoanService.InvalidDashboardResponseMessage, Await(wrongRole.GetSummaryAsync()).Message, "vai trò Reader → InvalidDashboardResponseMessage");

        var (nullLibrarian, _, _) = Create(_ => Json(HttpStatusCode.OK, new DashboardDto { Role = ContractRole.Librarian, Librarian = null }));
        Eq(ApiLoanService.InvalidDashboardResponseMessage, Await(nullLibrarian.GetSummaryAsync()).Message, "Librarian=null → InvalidDashboardResponseMessage");

        // Lỗi 401, 403, 500, mất mạng
        var (unauth, _, f401) = Create(_ => Err(HttpStatusCode.Unauthorized, null, "401"));
        Check(!Await(unauth.GetSummaryAsync()).Success && f401.Failures.Single().Kind == ApiFailureKind.Unauthorized, "401 → Unauthorized");

        var (forbid, _, _) = Create(_ => Err(HttpStatusCode.Forbidden, ApiErrorCodes.AccountLocked, "Khóa"));
        Eq(ApiErrorCodes.AccountLocked, Await(forbid.GetSummaryAsync()).ErrorCode, "403 ACCOUNT_LOCKED → ErrorCode");

        var (srvErr, _, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Eq(ApiFailure.ServerMessage, Await(srvErr.GetSummaryAsync()).Message, "500 → ServerMessage");

        var (netErr, _, _) = Create(_ => throw new HttpRequestException("down"));
        Eq(ApiFailure.NetworkMessage, Await(netErr.GetSummaryAsync()).Message, "mất mạng → NetworkMessage");

        // Tích hợp LibrarianDashboardViewModel không đổi ViewModel
        var session = new DemoSessionContext();
        session.SignIn(new LIBERO.Services.Auth.AuthenticatedUser("2", "Nguyễn Thị Lan", "lan@libero.local", UiRole.Librarian));
        var vm = new LibrarianDashboardViewModel(
            new MockBookService(), svc, new MockReservationService(), session, new V.FakeNav(), MockClock.Instance);
        V.WaitIdle(() => vm.IsLoading);
        Eq("7", vm.BorrowedTodayText, "LibrarianDashboardViewModel hiển thị BorrowsToday từ API");
        Eq("4", vm.ReturnedTodayText, "LibrarianDashboardViewModel hiển thị ReturnsToday từ API");
        Eq("3", vm.OverdueText, "LibrarianDashboardViewModel hiển thị OverdueLoanCount từ API");
    }

    private static void ManageBooksInUseCopiesUsesBorrowedAndReservedOnly()
    {
        Group("Review 8B · ManageBooksViewModel.InUseCopiesText chỉ cộng Borrowed + Reserved, không cộng Hỏng/Mất");

        var vm = new ManageBooksViewModel(
            new FixedStockBookService(new BookStockSummary(
                TotalTitles: 6,
                TotalCopies: 18,
                AvailableCopies: 11,
                BorrowedCopies: 5,
                ReservedCopies: 0,
                UnavailableCopies: 2)),
            new CsvBookExportService(),
            new V.FakeFiles(),
            new V.FakeToasts(),
            new V.FakeNav(),
            new V.FakeDialogs());
        V.WaitFor(() => !vm.IsLoading);

        Eq("6", vm.TitlesText, "TitlesText");
        Eq("18", vm.TotalCopiesText, "TotalCopiesText");
        Eq("11", vm.AvailableCopiesText, "AvailableCopiesText");
        Eq("5", vm.InUseCopiesText, "InUseCopiesText = 5 (không cộng 2 bản Hỏng/Mất)");
        Eq("2", vm.UnavailableCopiesText, "Issue #42 · UnavailableCopiesText = 2 (Hỏng / mất)");
    }

    private sealed class FixedStockBookService(BookStockSummary summary) : IBookService
    {
        private readonly MockBookService _mock = new();
        public Task<ServiceResult<LIBERO.Models.PagedResult<Book>>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default) => _mock.GetBooksAsync(query, cancellationToken);
        public Task<ServiceResult<IReadOnlyList<string>>> GetCategoriesAsync(CancellationToken cancellationToken = default) => _mock.GetCategoriesAsync(cancellationToken);
        public Task<ServiceResult<Book?>> GetBookAsync(string id, CancellationToken cancellationToken = default) => _mock.GetBookAsync(id, cancellationToken);
        public Task<ServiceResult<BookStockSummary>> GetStockSummaryAsync(CancellationToken cancellationToken = default) => Task.FromResult(ServiceResult<BookStockSummary>.Ok(summary));
        public Task<ServiceResult<Book?>> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default) => _mock.GetBookByCodeAsync(code, cancellationToken);
        public Task<ServiceResult<IReadOnlyList<Book>>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default) => _mock.GetLowStockBooksAsync(maxAvailable, cancellationToken);
        public Task<ServiceResult<ScannedCopy?>> FindCopyAsync(string barcode, CancellationToken cancellationToken = default) => _mock.FindCopyAsync(barcode, cancellationToken);
        public Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default) => _mock.AddBookAsync(draft, cancellationToken);
        public Task<ServiceResult<Book>> UpdateBookAsync(string id, BookDraft draft, CancellationToken cancellationToken = default) => _mock.UpdateBookAsync(id, draft, cancellationToken);
        public Task<ServiceResult<Book>> UploadCoverAsync(string bookId, string filePath, CancellationToken cancellationToken = default) => _mock.UploadCoverAsync(bookId, filePath, cancellationToken);
        public Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default) => _mock.AddCopiesAsync(bookId, copies, cancellationToken);
        public Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, string? startBarcode, CancellationToken cancellationToken = default) => _mock.AddCopiesAsync(bookId, copies, startBarcode, cancellationToken);
        public Task<ServiceResult<IReadOnlyList<BookCopy>>> GetCopiesAsync(string bookId, CancellationToken cancellationToken = default) => _mock.GetCopiesAsync(bookId, cancellationToken);
        public Task<ServiceResult<BookCopy>> SetCopyConditionAsync(string barcode, LIBERO.Models.CopyCondition condition, string note, CancellationToken cancellationToken = default) => _mock.SetCopyConditionAsync(barcode, condition, note, cancellationToken);
        public Task<ServiceResult<BookCopy>> UpdateCopyAsync(string barcode, string location, string note, CancellationToken cancellationToken = default) => _mock.UpdateCopyAsync(barcode, location, note, cancellationToken);
        public Task<ServiceResult<IReadOnlyList<Book>>> GetFeaturedBooksAsync(int count = 5, CancellationToken cancellationToken = default) => _mock.GetFeaturedBooksAsync(count, cancellationToken);
    }

    private static void BorrowDeskUnpaidFinesShowsCollectDebtButtonAndUnlocks()
    {
        Group("Issue #40 · Quầy mượn hiện thẻ độc giả và nút Thu tiền mặt khi 409 READER_HAS_UNPAID_FINES");

        var paid = false;
        var (svc, _, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/readers/22520001/eligibility")
            {
                return paid
                    ? Json(HttpStatusCode.OK, new ReaderEligibilityDto
                    {
                        UserCode = "22520001", FullName = "Lê Minh Anh", ActiveLoanCount = 1, MaxLoans = 5, UnpaidFineAmount = 0m
                    })
                    : Err(HttpStatusCode.Conflict, ApiErrorCodes.ReaderHasUnpaidFines, "Tài khoản nợ phạt 415.000 ₫. Cần thanh toán trước khi mượn.");
            }

            if (path.StartsWith("/api/fines?userCode=22520001&status=Unpaid", StringComparison.Ordinal))
            {
                var items = paid
                    ? Array.Empty<FineDto>()
                    : new[]
                    {
                        new FineDto
                        {
                            FineId = 1, LoanCode = "TX-2401", ReaderUserCode = "22520001", ReaderName = "Lê Minh Anh",
                            FineType = ContractFineType.Overdue, OverdueDays = 3, Amount = 15_000m,
                            Reason = "Trả sách quá hạn 3 ngày", Status = ContractFineStatus.Unpaid, CreatedAt = DateTimeOffset.UtcNow
                        },
                        new FineDto
                        {
                            FineId = 2, LoanCode = "TX-2401", ReaderUserCode = "22520001", ReaderName = "Lê Minh Anh",
                            FineType = ContractFineType.Damaged, Amount = 400_000m,
                            Reason = "Đền bù làm hỏng sách", Status = ContractFineStatus.Unpaid, CreatedAt = DateTimeOffset.UtcNow
                        }
                    };
                return Json(HttpStatusCode.OK, new ContractPagedFines { Items = items, Page = 1, PageSize = 100, TotalCount = items.Length });
            }

            if (path is "/api/fines/1/collect" or "/api/fines/2/collect")
            {
                paid = true;
                return Json(HttpStatusCode.OK, new FineDto
                {
                    FineId = path.Contains("/1/") ? 1 : 2, LoanCode = "TX-2401", ReaderUserCode = "22520001", ReaderName = "Lê Minh Anh",
                    FineType = path.Contains("/1/") ? ContractFineType.Overdue : ContractFineType.Damaged,
                    Amount = path.Contains("/1/") ? 15_000m : 400_000m,
                    Reason = "Đã thu", Status = ContractFineStatus.Paid, CreatedAt = DateTimeOffset.UtcNow, PaidAt = DateTimeOffset.UtcNow
                });
            }

            return Err(HttpStatusCode.NotFound, null, "404");
        });

        var dialogs = new V.FakeDialogs { ConfirmResult = true };
        var vm = new BorrowDeskViewModel(svc, new V.FakeToasts(), dialogs);
        vm.MemberCode = "22520001";
        vm.VerifyMemberCommand.Execute(null);
        V.WaitFor(() => vm.HasIneligibleReason || vm.HasMember);

        Check(vm.HasMember, "409 READER_HAS_UNPAID_FINES vẫn hiện thẻ độc giả");
        Eq("—", vm.ActiveLoansText, "nhánh 409 chưa có ActiveLoanCount từ server → hiện '—' thay vì 0 / 5 giả");
        Check(vm.HasDebt && vm.DebtText.Contains("415"), "hiện đúng tổng nợ 415.000 ₫ để bật nút Thu tiền mặt");
        Check(!vm.IsEligible, "vẫn khóa mượn khi chưa thu nợ");

        if (vm.CollectDebtCommand.CanExecute(null))
        {
            vm.CollectDebtCommand.Execute(null);
            V.WaitFor(() => vm.IsEligible);
        }
        Check(vm.IsEligible && !vm.HasDebt, "thu tiền mặt xong → hết nợ và mở khóa mượn");
        Eq("1 / 5", vm.ActiveLoansText, "thu nợ xong nạp lại eligibility → hiện đúng 1 / 5");
    }

    private static void BorrowDeskUsesServerMaxLoans()
    {
        Group("Issue #43 · Quầy mượn hiển thị và kiểm tra theo MaxLoans từ server thay vì hằng số 5");

        var atLimit = false;
        var (svc, _, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/readers/22520002/eligibility")
            {
                return Json(HttpStatusCode.OK, new ReaderEligibilityDto
                {
                    UserCode = "22520002", FullName = "Trần Thị B", ActiveLoanCount = atLimit ? 2 : 1, MaxLoans = 2, UnpaidFineAmount = 0m
                });
            }

            if (path.StartsWith("/api/books/lookup", StringComparison.Ordinal))
                return Json(HttpStatusCode.OK, Lookup(90, "LB-B002-2", 9));

            return Err(HttpStatusCode.NotFound, null, "404");
        });

        var toasts = new V.FakeToasts();
        var vm = new BorrowDeskViewModel(svc, toasts, new V.FakeDialogs());
        vm.MemberCode = "22520002";
        vm.VerifyMemberCommand.Execute(null);
        V.WaitFor(() => vm.HasMember);

        Eq("1 / 2", vm.ActiveLoansText, "hiển thị / 2 theo MaxLoans của server");

        atLimit = true;
        vm.VerifyMemberCommand.Execute(null);
        V.WaitFor(() => vm.ActiveLoansText == "2 / 2");
        vm.BookCode = "LB-B002-2";
        vm.AddBookCommand.Execute(null);
        V.WaitFor(() => toasts.Shown.Any(t => t.Message.Contains("2/2")));
        Check(toasts.Shown.Any(t => t.Kind == ToastKind.Danger && t.Message.Contains("2/2")), "chặn quét thêm sách khi đạt hạn mức 2/2");
    }

    private static void MyLoansSplitsMultipleFinesPerLoan()
    {
        Group("Issue #41 · Tab Tiền phạt tách riêng từng khoản phạt thay vì gộp theo phiếu");

        var now = new DateTimeOffset(2026, 12, 12, 4, 0, 0, TimeSpan.Zero);
        var loan = new LoanDto
        {
            LoanId = 1, LoanCode = "TX-2401", ReaderUserCode = "22520001", ReaderName = "Lê Minh Anh",
            BookCopyId = 10, Barcode = "LB-B002-1", BookId = 2, BookTitle = "Clean Architecture", Isbn = "9780134494166",
            BorrowDate = now.AddDays(-17), DueDate = now.AddDays(-3), ReturnDate = now,
            RenewCount = 0, Status = ContractLoanStatus.Returned, ReturnCondition = ContractReturnCondition.Damaged,
            OverdueDays = 3, FineAmount = 415_000m, CanRenew = false
        };

        var (svc, _, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/dashboard")
            {
                return Json(HttpStatusCode.OK, new DashboardDto
                {
                    Role = LIBERO.Contracts.Users.UserRole.Reader,
                    Reader = new ReaderDashboardDto
                    {
                        ActiveLoanCount = 1,
                        MaxLoans = 2,
                        ActiveReservationCount = 0,
                        UnpaidFineAmount = 415_000m,
                        DueSoonLoans = Array.Empty<LoanDto>(),
                        NewArrivals = Array.Empty<BookSummaryDto>()
                    }
                });
            }
            if (path.StartsWith("/api/loans/mine", StringComparison.Ordinal))
                return Json(HttpStatusCode.OK, new ContractPagedLoans { Items = [loan], Page = 1, PageSize = 100, TotalCount = 1 });
            if (path.StartsWith("/api/fines/mine", StringComparison.Ordinal))
            {
                return Json(HttpStatusCode.OK, new ContractPagedFines
                {
                    Items =
                    [
                        new FineDto
                        {
                            FineId = 1, LoanCode = "TX-2401", FineType = ContractFineType.Overdue, OverdueDays = 3,
                            Amount = 15_000m, Reason = "Trả sách quá hạn 3 ngày", Status = ContractFineStatus.Unpaid, CreatedAt = now
                        },
                        new FineDto
                        {
                            FineId = 2, LoanCode = "TX-2401", FineType = ContractFineType.Damaged,
                            Amount = 400_000m, Reason = "Đền bù làm hỏng sách", Status = ContractFineStatus.Unpaid, CreatedAt = now
                        }
                    ],
                    Page = 1, PageSize = 100, TotalCount = 2
                });
            }

            return Err(HttpStatusCode.NotFound, null, "404");
        });

        var vm = new MyLoansViewModel(svc, new V.FakeSession(), new V.FakeToasts(), new V.FakeNav());
        V.WaitIdle(() => vm.IsLoading);

        Eq(2, vm.FineRows.Count, "hiển thị 2 dòng phạt riêng biệt cho cùng phiếu TX-2401");
        Eq("Tiền phạt (2)", vm.FineTabText, "nhãn tab đếm đủ 2 khoản phạt");
        Check(vm.RulesText.Contains("tối đa 2 cuốn"), "MyLoansViewModel đồng bộ MaxBooks = 2 từ /api/dashboard");
        Check(vm.FineRows.All(r => r.Id == "TX-2401" && r.Title == "Clean Architecture" && r.BookId == "2"), "giữ đúng LoanCode và BookId trên từng dòng phạt");
        Check(vm.FineRows.Any(r => r.Amount == 15_000m && r.FineReason.Contains("quá hạn"))
              && vm.FineRows.Any(r => r.Amount == 400_000m && r.FineReason.Contains("hỏng")),
            "tách đúng khoản 15.000 ₫ quá hạn và 400.000 ₫ đền bù");
        Check(vm.UnpaidFineText.Contains("415"), "tổng nợ chưa thanh toán vẫn là 415.000 ₫");

        var (readerLoansSvc, _, _) = Create(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (path == "/api/dashboard")
            {
                return Json(HttpStatusCode.OK, new DashboardDto
                {
                    Role = LIBERO.Contracts.Users.UserRole.Reader,
                    Reader = new ReaderDashboardDto
                    {
                        ActiveLoanCount = 1,
                        MaxLoans = 2,
                        ActiveReservationCount = 0,
                        UnpaidFineAmount = 0m,
                        DueSoonLoans = Array.Empty<LoanDto>(),
                        NewArrivals = Array.Empty<BookSummaryDto>()
                    }
                });
            }
            if (path.StartsWith("/api/loans/mine", StringComparison.Ordinal))
                return Json(HttpStatusCode.OK, new ContractPagedLoans { Items = [SampleLoan(5, "LB-5", 2)], Page = 1, PageSize = 100, TotalCount = 1 });
            return Err(HttpStatusCode.NotFound, null, "404");
        });
        var readerDash = new ReaderDashboardViewModel(
            new MockBookService(), readerLoansSvc, new MockReservationService(), new V.FakeSession(), new V.FakeNav());
        V.WaitIdle(() => readerDash.IsLoading);
        Eq("1 / 2", readerDash.ActiveLoansText, "ReaderDashboardViewModel đồng bộ MaxBooks = 2 từ /api/dashboard");
    }

    private static void FeatureFlagSelection()
    {
        Group("FE-302 · Cờ Api:UseLoans bật/tắt được; tắt thì quay về mock");

        var client = ApiClientFactory.Create(new ApiOptions(), new InMemoryTokenStore());
        var books = new ApiBookService(client);
        var mock = ServiceSelector.Pick<ILoanService>("Loans", useApi: false, () => new MockLoanService(), () => new ApiLoanService(client, books));
        var real = ServiceSelector.Pick<ILoanService>("Loans", useApi: true, () => new MockLoanService(), () => new ApiLoanService(client, books));

        Check(mock is MockLoanService, "Cờ tắt → MockLoanService");
        Check(real is ApiLoanService, "Cờ bật → ApiLoanService");
    }
}
