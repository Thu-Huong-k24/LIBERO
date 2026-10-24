using System.ComponentModel.DataAnnotations;

namespace LIBERO.Contracts.Loans;

/// <summary>Xác nhận mượn tại quầy (UC-10 bước 7, SDD "POST /api/loans {userCode, copyIds[]}").</summary>
public sealed class CreateLoansRequest
{
    /// <summary>Mã thẻ độc giả (BR-26).</summary>
    public required string UserCode { get; init; }

    /// <summary>Các bản sao trong phiếu tạm. Không được rỗng (UC-10 [E5]); tối đa theo BR-01/BR-12.</summary>
    [MinLength(1)]
    public required IReadOnlyList<int> BookCopyIds { get; init; }
}
