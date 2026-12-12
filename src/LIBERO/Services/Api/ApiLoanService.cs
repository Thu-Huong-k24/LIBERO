using System.Globalization;
using BookLookupResultDto = LIBERO.Contracts.Books.BookLookupResultDto;
using ApiErrorCodes = LIBERO.Contracts.Common.ApiErrorCodes;
using DashboardDto = LIBERO.Contracts.Dashboard.DashboardDto;
using LIBERO.Contracts.Loans;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractFineStatus = LIBERO.Contracts.Loans.FineStatus;
using ContractLoanStatus = LIBERO.Contracts.Loans.LoanStatus;
using ContractReturnCondition = LIBERO.Contracts.Loans.ReturnCondition;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using UiLoanStatus = LIBERO.Models.LoanStatus;
using UiReturnCondition = LIBERO.Models.ReturnCondition;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="ILoanService"/> gọi <c>LIBERO.Api</c> (FE-302 phần 1 &amp; phần 2, FE-501 phần thu phạt, BE-307 dashboard thủ thư,
/// CONTRACT_MAPPING #32–#39, #54–#55): kiểm tra thẻ (<c>GET /api/readers/{code}/eligibility</c>), quét bản sao (<c>GET /api/books/lookup?barcode=</c>),
/// lập phiếu (<c>POST /api/loans</c>), xem trước trả (<c>GET /api/loans/by-barcode/{barcode}</c>), xác nhận trả
/// (<c>POST /api/loans/{id}/return</c>), phiếu và phạt của độc giả (<c>GET /api/loans/mine</c>, <c>GET /api/fines/mine</c>),
/// gia hạn (<c>POST /api/loans/{id}/renew</c>), thu phạt tồn đọng (<c>GET /api/fines</c>, <c>PUT /api/fines/{id}/collect</c>)
/// và số liệu tổng quan thủ thư (<c>GET /api/dashboard</c>, BE-307).
/// </summary>
/// <param name="books">Dịch vụ sách dùng để quét mã vạch bản sao thành <see cref="ScannedCopy"/> (<c>GET /api/books/lookup?barcode=</c>).</param>
public sealed class ApiLoanService(ApiClient api, IBookService books) : ILoanService
{
    public const string InvalidDashboardResponseMessage = "Máy chủ trả về số liệu tổng quan không hợp lệ. Vui lòng thử lại.";
    private static readonly CultureInfo Vietnamese = new("vi-VN");
    private const string BookLevelMessage =
        "Đây là ISBN/mã đầu sách, không dùng để mượn hoặc trả. Hãy quét mã vạch dán trên từng bản sao (dạng LB-000123).";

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
                member, dto.ActiveLoanCount, OverdueLoans: 0, dto.UnpaidFineAmount, IsEligible: true, Reason: null, MaxLoans: dto.MaxLoans));
        }

        // 409 READER_HAS_UNPAID_FINES: lấy thêm danh sách khoản phạt chưa thu (#54) để hiện thẻ độc giả và nút "Thu tiền mặt" (BR-16).
        if (result.Failure!.Kind == ApiFailureKind.Conflict && result.Failure.Code == ApiErrorCodes.ReaderHasUnpaidFines)
        {
            var encodedCode = Uri.EscapeDataString(code);
            var finesResult = await ApiPaging.FetchAllAsync<FineDto>(
                api,
                page => $"api/fines?userCode={encodedCode}&status=Unpaid&page={page}&pageSize={ApiPaging.PageSize}",
                dto => dto.FineId,
                $"Danh sách khoản phạt chưa thu của độc giả quá dài (hơn {ApiPaging.MaxItems} khoản).",
                cancellationToken);

            if (!finesResult.IsSuccess)
            {
                if (finesResult.Failure!.Kind is not (ApiFailureKind.NotFound or ApiFailureKind.Conflict))
                    return finesResult.Failure.ToServiceResult<BorrowEligibility>();
            }
            else if (finesResult.Value!.Count > 0)
            {
                var unpaidFines = finesResult.Value!;
                var first = unpaidFines[0];
                var member = new LibraryUser
                {
                    Id = string.IsNullOrWhiteSpace(first.ReaderUserCode) ? code : first.ReaderUserCode,
                    FullName = string.IsNullOrWhiteSpace(first.ReaderName) ? code : first.ReaderName,
                    Email = string.Empty,
                    Role = UserRole.Reader
                };
                return ServiceResult<BorrowEligibility>.Ok(new BorrowEligibility(
                    member, ActiveLoans: 0, OverdueLoans: 0, UnpaidFines: unpaidFines.Sum(f => f.Amount), IsEligible: false, Reason: result.Failure.Message, IsActiveLoansKnown: false))
                    with { ErrorCode = result.Failure.Code };
            }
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

        var loans = result.Value!.Loans.Select(dto => Map(dto)).ToList();
        if (loans.Count == 0)
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Máy chủ không trả phiếu mượn nào.");

        return ServiceResult<IReadOnlyList<Loan>>.Ok(
            loans,
            $"Mượn sách thành công: {loans.Count} cuốn, hạn trả {loans[0].DueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");
    }

    // ===== Đọc phiếu & phạt của độc giả (#36, #38) =====

    public async Task<ServiceResult<PagedResult<Loan>>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var onlyActive = query.Status is UiLoanStatus.Borrowing or UiLoanStatus.Overdue;
        var fetchedLoans = await FetchAllLoansAsync(onlyActive, cancellationToken);
        if (!fetchedLoans.IsSuccess)
            return fetchedLoans.Failure!.ToServiceResult<PagedResult<Loan>>();

        var fineGroups = new Dictionary<string, (bool IsPaid, DateTime? PaidAt)>(StringComparer.OrdinalIgnoreCase);
        if (fetchedLoans.Value!.Any(l => l.Status == ContractLoanStatus.Returned && l.FineAmount > 0m))
        {
            var fetchedFines = await FetchAllFinesAsync(cancellationToken);
            if (!fetchedFines.IsSuccess)
                return fetchedFines.Failure!.ToServiceResult<PagedResult<Loan>>();

            foreach (var group in fetchedFines.Value!.GroupBy(f => f.LoanCode, StringComparer.OrdinalIgnoreCase))
            {
                var isPaid = group.All(f => f.Status == ContractFineStatus.Paid);
                var paidTimes = group.Where(f => f.PaidAt is not null).Select(f => f.PaidAt!.Value.LocalDateTime).ToList();
                fineGroups[group.Key] = (isPaid, paidTimes.Count > 0 ? paidTimes.Max() : null);
            }
        }

        var filtered = fetchedLoans.Value!
            .Select(dto =>
            {
                var (isFinePaid, finePaidAt) = fineGroups.TryGetValue(dto.LoanCode, out var info)
                    ? info
                    : (false, (DateTime?)null);
                var loan = Map(dto, isFinePaid: isFinePaid, finePaidAt: finePaidAt);
                return (Dto: dto, Loan: loan);
            })
            .Where(x => query.Status == null || x.Loan.Status == query.Status)
            .Where(x => TextSearch.MatchesAny(
                query.Keyword,
                x.Dto.LoanCode,
                x.Loan.Id,
                x.Dto.BookTitle,
                x.Dto.Barcode,
                x.Dto.ReaderName,
                x.Dto.ReaderUserCode))
            .OrderByDescending(x => x.Loan.BorrowDate)
            .Select(x => x.Loan)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return ServiceResult<PagedResult<Loan>>.Ok(new PagedResult<Loan>(items, filtered.Count, page, pageSize));
    }

    public async Task<ServiceResult<IReadOnlyDictionary<string, ServiceResult>>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default)
    {
        var fetched = await FetchAllLoansAsync(onlyActive: true, cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<IReadOnlyDictionary<string, ServiceResult>>();

        var checks = new Dictionary<string, ServiceResult>(fetched.Value!.Count, StringComparer.Ordinal);
        foreach (var dto in fetched.Value!)
        {
            checks[ApiIds.ToUi(dto.LoanId)] = dto.CanRenew
                ? ServiceResult.Ok()
                : ServiceResult.Fail(RenewalFailureReason(dto));
        }

        return ServiceResult<IReadOnlyDictionary<string, ServiceResult>>.Ok(checks);
    }

    public async Task<ServiceResult<IReadOnlyList<FineItem>>> GetMyFinesAsync(string userId, CancellationToken cancellationToken = default)
    {
        var fetched = await FetchAllFinesAsync(cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<IReadOnlyList<FineItem>>();

        var items = fetched.Value!
            .Select(dto => new FineItem
            {
                Id = ApiIds.ToUi(dto.FineId),
                LoanId = dto.LoanCode,
                LoanCode = dto.LoanCode,
                Reason = !string.IsNullOrWhiteSpace(dto.Reason) ? dto.Reason : dto.FineType switch
                {
                    FineType.Lost => "Làm mất sách",
                    FineType.Damaged => "Làm hỏng sách",
                    _ => dto.OverdueDays is { } d ? $"Trả sách quá hạn {d} ngày" : "Phạt quá hạn"
                },
                Amount = dto.Amount,
                IsPaid = dto.Status == ContractFineStatus.Paid,
                IsProvisional = false,
                CreatedAt = dto.CreatedAt.LocalDateTime,
                PaidAt = dto.PaidAt?.LocalDateTime
            })
            .ToList();

        return ServiceResult<IReadOnlyList<FineItem>>.Ok(items);
    }

    public async Task<ServiceResult<int>> GetMaxActiveLoansAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<DashboardDto>("api/dashboard", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<int>();

        var dto = result.Value;
        if (dto is null || dto.Role != ContractRole.Reader || dto.Reader is null)
            return ServiceResult<int>.Fail(InvalidDashboardResponseMessage);

        return ServiceResult<int>.Ok(dto.Reader.MaxLoans);
    }

    // ===== Trả sách (#34, #35) & Gia hạn (#37) =====

    public async Task<ServiceResult<Loan>> FindActiveLoanAsync(string code, CancellationToken cancellationToken = default)
    {
        var barcode = code?.Trim() ?? string.Empty;
        if (barcode.Length == 0)
            return ServiceResult<Loan>.Fail("Nhập hoặc quét mã vạch của bản sao cần trả.");

        var result = await api.GetAsync<LoanReturnPreviewDto>(
            $"api/loans/by-barcode/{Uri.EscapeDataString(barcode)}", cancellationToken);

        if (result.IsSuccess)
            return ServiceResult<Loan>.Ok(Map(result.Value!.Loan, bookPrice: result.Value.BookPrice));

        if (result.Failure!.Kind == ApiFailureKind.NotFound && LooksLikeIsbn(barcode))
            return ServiceResult<Loan>.Fail(BookLevelMessage);

        return result.Failure.ToServiceResult<Loan>();
    }

    public async Task<ServiceResult<Loan>> ReturnBookAsync(string loanId, UiReturnCondition condition, bool feeCollected, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(loanId, out var id))
            return ServiceResult<Loan>.Fail("Mã phiếu mượn không hợp lệ.");

        var result = await api.PostAsync<ReturnLoanResponse>(
            $"api/loans/{id.ToString(CultureInfo.InvariantCulture)}/return",
            new ReturnLoanRequest { Condition = MapToContractCondition(condition), CashCollected = feeCollected },
            cancellationToken);

        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<Loan>();

        var outcome = result.Value!;
        var fines = outcome.Fines ?? [];
        var total = fines.Count > 0 ? fines.Sum(f => f.Amount) : outcome.Loan.FineAmount;
        var isFinePaid = fines.Count > 0 ? fines.All(f => f.Status == ContractFineStatus.Paid) : total > 0m && feeCollected;
        var paidTimes = fines.Where(f => f.PaidAt is not null).Select(f => f.PaidAt!.Value.LocalDateTime).ToList();
        DateTime? finePaidAt = paidTimes.Count > 0 ? paidTimes.Max() : null;

        var mapped = Map(outcome.Loan, isFinePaid: isFinePaid, finePaidAt: finePaidAt);
        var message = total <= 0m
            ? "Trả sách thành công, đã cập nhật tồn kho."
            : feeCollected
                ? $"Trả sách thành công, đã ghi nhận thu {string.Format(Vietnamese, "{0:N0}", total)} ₫ tiền mặt."
                : $"Đã ghi nhận trả sách. Khoản {string.Format(Vietnamese, "{0:N0}", total)} ₫ chưa thu được ghi nhận là nợ phạt (khóa mượn mới và đặt giữ theo BR-05).";

        return ServiceResult<Loan>.Ok(mapped, message);
    }

    public async Task<ServiceResult> RenewAsync(string loanId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(loanId, out var id))
            return ServiceResult.Fail("Mã phiếu mượn không hợp lệ.");

        var result = await api.PostAsync<LoanDto>(
            $"api/loans/{id.ToString(CultureInfo.InvariantCulture)}/renew", null, cancellationToken);

        return result.IsSuccess
            ? ServiceResult.Ok($"Gia hạn thành công. Hạn trả mới: {result.Value!.DueDate.LocalDateTime.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.")
            : result.Failure!.ToServiceResult();
    }

    // ===== Thu phạt tồn đọng (#54, #55, FE-501) =====

    public async Task<ServiceResult<decimal>> CollectFinesAsync(string memberId, CancellationToken cancellationToken = default)
    {
        var userCode = memberId?.Trim() ?? string.Empty;
        if (userCode.Length == 0)
            return ServiceResult<decimal>.Fail("Nhập hoặc quét mã thẻ độc giả.");

        var encodedCode = Uri.EscapeDataString(userCode);
        var fetched = await ApiPaging.FetchAllAsync<FineDto>(
            api,
            page => $"api/fines?userCode={encodedCode}&status=Unpaid&page={page}&pageSize={ApiPaging.PageSize}",
            dto => dto.FineId,
            $"Danh sách khoản phạt chưa thu của độc giả quá dài (hơn {ApiPaging.MaxItems} khoản).",
            cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<decimal>();

        var unpaidFines = fetched.Value!;
        if (unpaidFines.Count == 0)
            return ServiceResult<decimal>.Fail("Độc giả không có khoản nợ phạt nào cần thu.");

        // Hợp đồng chỉ có thu từng khoản (#55), nên không thu được "tất cả hoặc không gì". Review PR-27:
        // - 409 FINE_ALREADY_PAID: khoản đã được thu (vd. ở quầy khác) — đúng trạng thái mong muốn, bỏ qua và thu tiếp.
        // - Lỗi khác sau khi đã thu một phần: báo rõ đã thu bao nhiêu để thủ thư không thu tiền mặt hai lần; bấm thu lại sẽ chỉ thu phần còn lại.
        var totalCollected = 0m;
        var collectedCount = 0;
        var alreadyPaidCount = 0;
        foreach (var fine in unpaidFines)
        {
            var collected = await api.PutAsync<FineDto>(
                $"api/fines/{fine.FineId.ToString(CultureInfo.InvariantCulture)}/collect",
                null,
                cancellationToken);
            if (collected.IsSuccess)
            {
                totalCollected += collected.Value!.Amount;
                collectedCount++;
                continue;
            }

            if (collected.Failure!.Code == ApiErrorCodes.FineAlreadyPaid)
            {
                alreadyPaidCount++;
                continue;
            }

            if (collectedCount == 0)
                return collected.Failure.ToServiceResult<decimal>();

            var partial = collected.Failure.ToServiceResult<decimal>();
            return new ServiceResult<decimal>(false, totalCollected,
                $"Đã thu {Money(totalCollected)} ({collectedCount}/{unpaidFines.Count} khoản). " +
                $"Khoản còn lại chưa thu được: {collected.Failure.Message} Bấm thu lại để thu phần còn lại.")
            {
                ErrorCode = partial.ErrorCode,
                FieldErrors = partial.FieldErrors
            };
        }

        if (collectedCount == 0)
            return ServiceResult<decimal>.Ok(0m, "Các khoản nợ phạt của độc giả đã được thu trước đó, không thu thêm.");

        var message = $"Đã thu {Money(totalCollected)} tiền mặt, xóa nợ phạt của độc giả.";
        if (alreadyPaidCount > 0)
            message += $" {alreadyPaidCount} khoản đã được thu trước đó nên không thu lại.";
        return ServiceResult<decimal>.Ok(totalCollected, message);
    }

    private static string Money(decimal amount) => string.Format(Vietnamese, "{0:N0} ₫", amount);

    // ===== Tổng quan thủ thư (BE-307, #39) =====

    public async Task<ServiceResult<LoanSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<DashboardDto>("api/dashboard", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<LoanSummary>();

        var dto = result.Value;
        if (dto is null || dto.Role != ContractRole.Librarian || dto.Librarian is null)
            return ServiceResult<LoanSummary>.Fail(InvalidDashboardResponseMessage);

        var librarian = dto.Librarian;
        return ServiceResult<LoanSummary>.Ok(new LoanSummary(
            ActiveLoans: 0,
            OverdueLoans: librarian.OverdueLoanCount,
            TotalFines: 0m,
            BorrowedToday: librarian.BorrowsToday,
            ReturnedToday: librarian.ReturnsToday));
    }

    // ===== Phân trang nội bộ & Ánh xạ =====

    private Task<ApiResult<List<LoanDto>>> FetchAllLoansAsync(bool onlyActive, CancellationToken ct)
    {
        var activeQuery = onlyActive ? "&onlyActive=true" : string.Empty;
        return ApiPaging.FetchAllAsync<LoanDto>(
            api,
            page => $"api/loans/mine?page={page}&pageSize={ApiPaging.PageSize}{activeQuery}",
            dto => dto.LoanId,
            $"Danh sách phiếu mượn quá dài (hơn {ApiPaging.MaxItems} phiếu). Vui lòng lọc theo trạng thái.",
            ct);
    }

    private Task<ApiResult<List<FineDto>>> FetchAllFinesAsync(CancellationToken ct)
        => ApiPaging.FetchAllAsync<FineDto>(
            api,
            page => $"api/fines/mine?page={page}&pageSize={ApiPaging.PageSize}",
            dto => dto.FineId,
            $"Danh sách khoản phạt quá dài (hơn {ApiPaging.MaxItems} khoản).",
            ct);

    private static string RenewalFailureReason(LoanDto dto)
    {
        if (dto.RenewCount >= LoanPolicy.MaxRenewals)
            return "Mỗi lượt mượn chỉ được gia hạn 1 lần.";
        if (dto.Status == ContractLoanStatus.Overdue)
            return "Sách đã quá hạn nên không thể gia hạn. Vui lòng trả sách tại quầy thủ thư.";
        return "Không thể gia hạn do tài khoản đang nợ phạt hoặc có độc giả khác đặt giữ.";
    }

    /// <summary>10 hoặc 13 chữ số (có thể có dấu gạch/khoảng trắng) là ISBN, không phải mã vạch bản sao (BR-19).</summary>
    private static bool LooksLikeIsbn(string code)
    {
        var digits = code.Replace("-", string.Empty).Replace(" ", string.Empty);
        return digits.Length is 10 or 13 && digits.All(char.IsDigit);
    }

    internal static Loan Map(LoanDto dto, decimal bookPrice = 0m, bool isFinePaid = false, DateTime? finePaidAt = null) => new()
    {
        // Id số của API (không phải mã TX-xxxx): trả sách/gia hạn dùng đúng id này. Mã hiển thị: LoanDto.LoanCode.
        Id = ApiIds.ToUi(dto.LoanId),
        LoanCode = dto.LoanCode,
        BookId = ApiIds.ToUi(dto.BookId),
        BookTitle = dto.BookTitle,
        BorrowerId = dto.ReaderUserCode,
        BorrowerName = dto.ReaderName,
        CopyBarcode = dto.Barcode,
        BorrowDate = dto.BorrowDate.LocalDateTime,
        DueDate = dto.DueDate.LocalDateTime,
        ReturnDate = dto.ReturnDate?.LocalDateTime,
        Fine = dto.FineAmount,
        OverdueDaysFromServer = dto.ReturnDate is null ? dto.OverdueDays : null,
        IsFinePaid = isFinePaid,
        FinePaidAt = finePaidAt,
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
            Price = bookPrice,
            CoverImagePath = dto.CoverImageUrl
        }
    };

    private static ContractReturnCondition MapToContractCondition(UiReturnCondition condition) => condition switch
    {
        UiReturnCondition.Good => ContractReturnCondition.Good,
        UiReturnCondition.Damaged => ContractReturnCondition.Damaged,
        UiReturnCondition.Lost => ContractReturnCondition.Lost,
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, null)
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
