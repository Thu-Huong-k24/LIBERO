using LIBERO.Api.Security;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Loans;

[ApiController]
[Route("api/loans")]
[Authorize]
public sealed class LoansController(
    LoanService service,
    LoanQueries queries,
    ICurrentUser currentUser) : ControllerBase
{
    private const int MaxUserCodeLength = 20;
    private const int MaxBarcodeLength = 50;

    /// <summary>
    /// Danh sách phiếu mượn của chính độc giả đang đăng nhập (CONTRACT_MAPPING #36, FR-LOAN-01/02, BR-03, BR-17).
    /// </summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<PagedResult<LoanDto>>> GetMine([FromQuery] MyLoansQuery request, CancellationToken ct)
        => Ok(await queries.GetMyLoansAsync(currentUser.UserId, request, ct));

    /// <summary>
    /// Lập phiếu mượn tại quầy cho cả giỏ (CONTRACT_MAPPING #33, FR-DESK-01/02/03, BR-01, BR-02, BR-07, BR-12, BR-13, BR-36, BR-38).
    /// Danh tính thủ thư lấy từ JWT. Một transaction: hoặc mọi phiếu cùng được tạo, hoặc không phiếu nào.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<CreateLoansResponse>> Create([FromBody] CreateLoansRequest request, CancellationToken ct)
    {
        var userCode = request.UserCode?.Trim() ?? string.Empty;
        var ids = request.BookCopyIds ?? [];
        ValidateRequest(userCode, ids);

        var created = (await service.CreateAsync(userCode, ids, currentUser.UserId, ct)).GetOrThrow();
        var loans = await queries.GetByIdsAsync(created.Select(l => l.LoanId).ToList(), ct);
        if (loans.Count != created.Count)
            throw new InvalidOperationException("Không đọc lại đủ phiếu mượn vừa lập.");

        return StatusCode(StatusCodes.Status201Created, new CreateLoansResponse { Loans = loans });
    }

    /// <summary>
    /// Xem trước thông tin trả sách và phạt tạm tính theo mã vạch bản sao (CONTRACT_MAPPING #34, FR-DESK-04, BR-06, BR-17).
    /// </summary>
    [HttpGet("by-barcode/{barcode}")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<LoanReturnPreviewDto>> GetByBarcode(string barcode, CancellationToken ct)
    {
        var trimmed = barcode?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Length > MaxBarcodeLength)
        {
            throw ApiException.Validation(new Dictionary<string, string[]>
            {
                ["Barcode"] =
                [
                    trimmed.Length == 0
                        ? "Mã vạch bản sao không được để trống."
                        : $"Mã vạch bản sao tối đa {MaxBarcodeLength} ký tự."
                ]
            });
        }

        var preview = (await service.PreviewReturnByBarcodeAsync(trimmed, ct)).GetOrThrow();
        var loanDto = (await queries.GetByIdsAsync([preview.Loan.LoanId], ct)).SingleOrDefault()
            ?? throw new InvalidOperationException($"Không đọc lại được phiếu mượn {preview.Loan.LoanId}.");

        return Ok(new LoanReturnPreviewDto
        {
            Loan = loanDto,
            BookPrice = preview.BookPrice,
            CompensationAmount = preview.CompensationAmount
        });
    }

    /// <summary>
    /// Xác nhận trả sách, cập nhật tồn kho và tạo/thu khoản phạt (CONTRACT_MAPPING #35, FR-DESK-05…07, BR-05, BR-06, BR-09, BR-16, BR-18, BR-36, BR-38).
    /// </summary>
    [HttpPost("{id:int}/return")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<ReturnLoanResponse>> Return(int id, [FromBody] ReturnLoanRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Condition))
        {
            throw ApiException.Validation(new Dictionary<string, string[]>
            {
                [nameof(ReturnLoanRequest.Condition)] = ["Tình trạng trả sách không hợp lệ."]
            });
        }

        var outcome = (await service.ReturnAsync(id, request.Condition, request.CashCollected, currentUser.UserId, ct)).GetOrThrow();
        var loanDto = (await queries.GetByIdsAsync([outcome.Loan.LoanId], ct)).SingleOrDefault()
            ?? throw new InvalidOperationException($"Không đọc lại được phiếu mượn {outcome.Loan.LoanId}.");
        var fines = await queries.GetFinesByIdsAsync(outcome.Fines.Select(f => f.FineId).ToList(), ct);

        return Ok(new ReturnLoanResponse { Loan = loanDto, Fines = fines });
    }

    /// <summary>
    /// Gia hạn phiếu mượn thêm 7 ngày, tối đa 1 lần theo BR-03 (CONTRACT_MAPPING #37, FR-REN-01, UC-12).
    /// Danh tính độc giả lấy từ JWT; kiểm quyền sở hữu và 4 điều kiện BR-03 dưới khóa transaction.
    /// </summary>
    [HttpPost("{id:int}/renew")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<LoanDto>> Renew(int id, CancellationToken ct)
    {
        if (id <= 0)
            throw Violations.LoanNotFound().ToApiException();

        var renewed = (await service.RenewAsync(id, currentUser.UserId, ct)).GetOrThrow();
        var loanDto = (await queries.GetByIdsAsync([renewed.LoanId], ct)).SingleOrDefault()
            ?? throw new InvalidOperationException($"Không đọc lại được phiếu mượn {renewed.LoanId}.");

        return Ok(loanDto);
    }

    private static void ValidateRequest(string userCode, IReadOnlyList<int> ids)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (userCode.Length == 0)
            errors[nameof(CreateLoansRequest.UserCode)] = ["Mã thẻ độc giả không được để trống."];
        else if (userCode.Length > MaxUserCodeLength)
            errors[nameof(CreateLoansRequest.UserCode)] = [$"Mã thẻ độc giả tối đa {MaxUserCodeLength} ký tự."];

        if (ids.Count == 0)
            errors[nameof(CreateLoansRequest.BookCopyIds)] = ["Phiếu mượn phải có ít nhất một bản sao."];
        else if (ids.Any(id => id <= 0))
            errors[nameof(CreateLoansRequest.BookCopyIds)] = ["Mã bản sao phải là số nguyên dương."];
        else if (ids.Distinct().Count() != ids.Count)
            errors[nameof(CreateLoansRequest.BookCopyIds)] = ["Phiếu mượn có bản sao trùng nhau."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }
}
