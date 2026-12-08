using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Data;
using static LIBERO.LogicTests.T;
using BookAvailabilityStatus = LIBERO.Contracts.Books.BookAvailabilityStatus;
using BookCopyDto = LIBERO.Contracts.Books.BookCopyDto;
using BookDetailDto = LIBERO.Contracts.Books.BookDetailDto;
using BookLookupResultDto = LIBERO.Contracts.Books.BookLookupResultDto;
using ContractCopyCondition = LIBERO.Contracts.Books.CopyCondition;
using ContractCopyStatus = LIBERO.Contracts.Books.CopyStatus;
using ContractLoanStatus = LIBERO.Contracts.Loans.LoanStatus;
using UiLoanStatus = LIBERO.Models.LoanStatus;

namespace LIBERO.LogicTests;

/// <summary>
/// FE-302 (phần 1): adapter <see cref="ApiLoanService"/> cho WPF (CONTRACT_MAPPING #32, #33; FR-DESK-01/02/03, BR-01, BR-07, BR-13, D-04).
/// Kiểm ánh xạ DTO → model UI, id <c>int</c> ↔ <c>string</c>, mã lỗi 400/401/403/409/500/mất mạng và cờ Api:UseLoans.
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
        UnwiredMethodsStayOnMock();
        FeatureFlagSelection();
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

    // ===== Phần chưa nối =====

    private static void UnwiredMethodsStayOnMock()
    {
        Group("FE-302 · Phần 2 (trả, gia hạn, danh sách) chưa nối: ủy quyền mock, không gọi HTTP");

        var (svc, stub, _) = Create(Server());
        var loans = Await(svc.GetLoansAsync(new LoanQuery()));
        Check(loans.Success, "GetLoansAsync chạy qua mock");
        Check(stub.Requests.Count == 0, "không có request HTTP cho phương thức chưa nối");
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
