using LIBERO.Api.Security;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Loans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Loans;

[ApiController]
[Route("api/readers")]
[Authorize]
public sealed class ReadersController(LoanService service) : ControllerBase
{
    private const int MaxUserCodeLength = 20;

    /// <summary>Kiểm tra thẻ và điều kiện mượn của độc giả (CONTRACT_MAPPING #32, FR-DESK-01, BR-07, BR-12, D-04).</summary>
    [HttpGet("{code}/eligibility")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<ReaderEligibilityDto>> CheckEligibility(string code, CancellationToken ct)
    {
        var trimmed = code?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Length > MaxUserCodeLength)
        {
            throw ApiException.Validation(new Dictionary<string, string[]>
            {
                ["Code"] =
                [
                    trimmed.Length == 0
                        ? "Mã thẻ độc giả không được để trống."
                        : $"Mã thẻ độc giả tối đa {MaxUserCodeLength} ký tự."
                ]
            });
        }

        var eligibility = (await service.CheckEligibilityAsync(trimmed, ct)).GetOrThrow();
        return Ok(new ReaderEligibilityDto
        {
            UserCode = eligibility.Reader.UserCode,
            FullName = eligibility.Reader.FullName,
            ActiveLoanCount = eligibility.ActiveLoanCount,
            MaxLoans = eligibility.MaxLoans,
            UnpaidFineAmount = eligibility.Reader.UnpaidFineAmount
        });
    }
}

