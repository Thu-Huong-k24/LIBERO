using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Loans;

/// <summary>
/// Thủ thư tìm khoản phạt của một độc giả để thu tiền mặt sau khi đã trả sách (PROVISIONAL, quyết định D-01):
/// BR-05/BR-16 khóa độc giả đến khi khoản phạt Paid, BR-38 coi "Thu phạt" là giao dịch riêng, prototype có
/// khoản "Chưa thu" và dòng audit "Thu phạt TX-2404".
/// </summary>
public sealed class FineSearchQuery : PagedQuery
{
    [StringLength(ValidationLimits.UserCodeMaxLength)]
    public string? UserCode { get; set; }

    public FineStatus? Status { get; set; }
}
