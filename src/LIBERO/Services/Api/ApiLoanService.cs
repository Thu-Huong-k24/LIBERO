using System.Globalization;
using BookLookupResultDto = LIBERO.Contracts.Books.BookLookupResultDto;
using LIBERO.Contracts.Loans;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractLoanStatus = LIBERO.Contracts.Loans.LoanStatus;
using ContractReturnCondition = LIBERO.Contracts.Loans.ReturnCondition;
using UiLoanStatus = LIBERO.Models.LoanStatus;
using UiReturnCondition = LIBERO.Models.ReturnCondition;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="ILoanService"/> gọi <c>LIBERO.Api</c> (FE-302 phần 1, CONTRACT_MAPPING #32 và #33): kiểm tra thẻ
/// (<c>GET /api/readers/{code}/eligibility</c>), quét bản sao (tra mã vạch qua <see cref="IBookService"/>) và lập phiếu
/// (<c>POST /api/loans</c>). Trả sách, gia hạn, danh sách phiếu/phạt (FE-302 phần 2, chờ BE-303/304/305) tạm ủy quyền cho
/// <paramref name="fallback"/> (<see cref="MockLoanService"/>) nên chưa phản ánh dữ liệu thật.
/// </summary>
/// <param name="books">Dịch vụ sách dùng để quét mã vạch bản sao thành <see cref="ScannedCopy"/> (<c>GET /api/books/lookup?barcode=</c>).</param>
public sealed class ApiLoanService(ApiClient api, IBookService books, ILoanService? fallback = null) : ILoanService
{
    private const string BookLevelMessage =
        "Đây là ISBN/mã đầu sách, không dùng để mượn hoặc trả. Hãy quét mã vạch dán trên từng bản sao (dạng LB-000123).";

    private readonly ILoanService _fallback = fallback ?? new MockLoanService();

    // ===== Kiểm tra thẻ (#32) =====

    public async Task<ServiceResult<BorrowEligibility>> GetBorrowEligibilityAsync(string memberId, CancellationToken cancellationToken = default)
    {
        var code = memberId?.Trim() ?? string.Empty;
        if (code.Length == 0)
            return ServiceResult<BorrowEligibility>.Fail("Nhập hoặc quét mã thẻ độc giả.");

        var result = await api.GetAsync<ReaderEligibilityDto>(
            $"api/readers/{Uri.EscapeDataString(code)}/eligibility", cancellationToken);

        if (result.IsSuccess)
        {
            var dto = result.Value!;
            var member = new LibraryUser
            {
                Id = dto.UserCode, // mã thẻ: các lệnh sau (quét, lập phiếu) nhận lại đúng giá trị này
                FullName = dto.FullName,
                Email = string.Empty,
                Role = UserRole.Reader
            };
            return ServiceResult<BorrowEligibility>.Ok(new BorrowEligibility(
                member, dto.ActiveLoanCount, OverdueLoans: 0, dto.UnpaidFineAmount, IsEligible: true, Reason: null));
        }

        // 404 và 409 (mã BR-07) là kết quả nghiệp vụ "không đủ điều kiện", không phải lỗi tải: thẻ hiện lý do.
        // Lỗi khác (401, 403, 500, mất mạng) là lỗi thật, để thủ thư không lập phiếu theo dữ liệu có thể lỗi thời.
        if (result.Failure!.Kind is ApiFailureKind.NotFound or ApiFailureKind.Conflict)
        {
            return ServiceResult<BorrowEligibility>.Ok(new BorrowEligibility(
                Member: null, ActiveLoans: 0, OverdueLoans: 0, UnpaidFines: 0, IsEligible: false, Reason: result.Failure.Message))
                with { ErrorCode = result.Failure.Code };
        }

        return result.Failure.ToServiceResult<BorrowEligibility>();
    }

    // ===== Quét bản sao =====

    public async Task<ServiceResult<ScannedCopy>> ScanCopyForBorrowAsync(string memberId, string code, CancellationToken cancellationToken = default)
    {
        var barcode = code?.Trim() ?? string.Empty;
        if (barcode.Length == 0)
            return ServiceResult<ScannedCopy>.Fail("Nhập hoặc quét mã vạch của bản sao.");

        var found = await books.FindCopyAsync(barcode, cancellationToken);
        if (!found.Success)
            return ServiceResult<ScannedCopy>.Fail(found.Message ?? "Không tra cứu được bản sao.") with { ErrorCode = found.ErrorCode };

        var scanned = found.Value;
        if (scanned is null)
            return ServiceResult<ScannedCopy>.Fail(LooksLikeIsbn(barcode) ? BookLevelMessage : "Không tìm thấy bản sao với mã vạch này.");

        // Kiểm sơ bộ cho thủ thư thấy lỗi sớm; máy chủ kiểm lại dưới khóa khi lập phiếu (BR-38) nên đây không phải hàng rào.
        // Bản đang giữ chỗ (Reserved) được để qua: chủ đơn chỉ máy chủ biết (BR-13), sai thì COPY_NOT_AVAILABLE lúc xác nhận.
        switch (scanned.Copy.Status)
        {
            case CopyStatus.Unavailable:
                return ServiceResult<ScannedCopy>.Fail(
                    $"Bản {scanned.Barcode} không khả dụng ({(scanned.Copy.Condition == CopyCondition.Lost ? "đã mất" : "đang hỏng hoặc đã rút")}), không thể cho mượn.");
            case CopyStatus.Borrowed:
                return ServiceResult<ScannedCopy>.Fail($"Bản {scanned.Barcode} đang được độc giả khác mượn.");
        }

        return ServiceResult<ScannedCopy>.Ok(scanned);
    }

    // ===== Lập phiếu (#33) =====

    public async Task<ServiceResult<IReadOnlyList<Loan>>> CreateLoansAsync(
        string memberId, IReadOnlyList<string> copyBarcodes, CancellationToken cancellationToken = default)
    {
        var userCode = memberId?.Trim() ?? string.Empty;
        if (userCode.Length == 0)
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Nhập hoặc quét mã thẻ độc giả.");

        var barcodes = (copyBarcodes ?? []).Select(b => b?.Trim() ?? string.Empty).ToList();
        if (barcodes.Count == 0)
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Chưa có bản sao nào trong phiếu mượn.");
        if (barcodes.Any(b => b.Length == 0))
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Phiếu mượn có mã vạch trống.");
        if (barcodes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != barcodes.Count)
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Phiếu mượn có mã vạch bị trùng.");

        // Máy chủ nhận id bản sao, không nhận mã vạch (model UI BookCopy cũng không mang id): tra từng mã vạch để lấy BookCopyId.
        // Không tìm thấy một mã thì dừng, chưa gọi POST.
        var copyIds = new List<int>(barcodes.Count);
        foreach (var barcode in barcodes)
        {
            var found = await api.GetAsync<BookLookupResultDto>(
                $"api/books/lookup?barcode={Uri.EscapeDataString(barcode)}", cancellationToken);
            if (!found.IsSuccess)
            {
                return found.Failure!.Kind == ApiFailureKind.NotFound
                    ? ServiceResult<IReadOnlyList<Loan>>.Fail($"Không tìm thấy bản sao với mã vạch {barcode}.")
                    : found.Failure.ToServiceResult<IReadOnlyList<Loan>>();
            }

            if (found.Value!.Copy is null)
                return ServiceResult<IReadOnlyList<Loan>>.Fail($"Không tìm thấy bản sao với mã vạch {barcode}.");

            copyIds.Add(found.Value.Copy.BookCopyId);
        }

        var result = await api.PostAsync<CreateLoansResponse>(
            "api/loans", new CreateLoansRequest { UserCode = userCode, BookCopyIds = copyIds }, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<IReadOnlyList<Loan>>();

        var loans = result.Value!.Loans.Select(Map).ToList();
        if (loans.Count == 0)
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Máy chủ không trả phiếu mượn nào.");

        return ServiceResult<IReadOnlyList<Loan>>.Ok(
            loans,
            $"Mượn sách thành công: {loans.Count} cuốn, hạn trả {loans[0].DueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");
    }

    // ===== Chưa nối API (FE-302 phần 2) =====

    public Task<ServiceResult<PagedResult<Loan>>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default)
        => _fallback.GetLoansAsync(query, cancellationToken);

    public Task<ServiceResult<LoanSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
        => _fallback.GetSummaryAsync(cancellationToken);

    public Task<ServiceResult<Loan>> FindActiveLoanAsync(string code, CancellationToken cancellationToken = default)
        => _fallback.FindActiveLoanAsync(code, cancellationToken);

    public Task<ServiceResult<decimal>> CollectFinesAsync(string memberId, CancellationToken cancellationToken = default)
        => _fallback.CollectFinesAsync(memberId, cancellationToken);

    public Task<ServiceResult<Loan>> ReturnBookAsync(string loanId, UiReturnCondition condition, bool feeCollected, CancellationToken cancellationToken = default)
        => _fallback.ReturnBookAsync(loanId, condition, feeCollected, cancellationToken);

    public Task<ServiceResult> RenewAsync(string loanId, CancellationToken cancellationToken = default)
        => _fallback.RenewAsync(loanId, cancellationToken);

    public Task<ServiceResult<IReadOnlyDictionary<string, ServiceResult>>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default)
        => _fallback.GetRenewalChecksAsync(userId, cancellationToken);

    // ===== Ánh xạ =====

    /// <summary>10 hoặc 13 chữ số (có thể có dấu gạch/khoảng trắng) là ISBN, không phải mã vạch bản sao (BR-19).</summary>
    private static bool LooksLikeIsbn(string code)
    {
        var digits = code.Replace("-", string.Empty).Replace(" ", string.Empty);
        return digits.Length is 10 or 13 && digits.All(char.IsDigit);
    }

    internal static Loan Map(LoanDto dto) => new()
    {
        // Id số của API (không phải mã TX-xxxx): trả sách/gia hạn (FE-302 phần 2) cần đúng id này. Mã hiển thị: LoanDto.LoanCode.
        Id = ApiIds.ToUi(dto.LoanId),
        BookId = ApiIds.ToUi(dto.BookId),
        BookTitle = dto.BookTitle,
        BorrowerId = dto.ReaderUserCode,
        BorrowerName = dto.ReaderName,
        CopyBarcode = dto.Barcode,
        BorrowDate = dto.BorrowDate.LocalDateTime,
        DueDate = dto.DueDate.LocalDateTime,
        ReturnDate = dto.ReturnDate?.LocalDateTime,
        Fine = dto.FineAmount,
        Status = MapStatus(dto.Status),
        RenewalCount = dto.RenewCount,
        ReturnCondition = dto.ReturnCondition is { } c ? MapCondition(c) : null,
        Book = new Book
        {
            Id = ApiIds.ToUi(dto.BookId),
            Title = dto.BookTitle,
            Author = string.Empty,
            Isbn = dto.Isbn,
            Category = string.Empty,
            CoverImagePath = dto.CoverImageUrl
        }
    };

    private static UiLoanStatus MapStatus(ContractLoanStatus status) => status switch
    {
        ContractLoanStatus.Borrowed => UiLoanStatus.Borrowing,
        ContractLoanStatus.Overdue => UiLoanStatus.Overdue,
        ContractLoanStatus.Returned => UiLoanStatus.Returned,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private static UiReturnCondition MapCondition(ContractReturnCondition condition) => condition switch
    {
        ContractReturnCondition.Good => UiReturnCondition.Good,
        ContractReturnCondition.Damaged => UiReturnCondition.Damaged,
        ContractReturnCondition.Lost => UiReturnCondition.Lost,
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, null)
    };
}
