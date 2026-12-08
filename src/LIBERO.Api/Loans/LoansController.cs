using LIBERO.Api.Auth;
using LIBERO.Api.Middleware;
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
