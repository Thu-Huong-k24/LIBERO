using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Users;

/// <summary>Khóa hoặc mở khóa tài khoản (UC-04 bước 5–6, BR-30). Lý do bắt buộc khi khóa.</summary>
public sealed class SetUserLockRequest : IValidatableObject
{
    /// <summary>true = khóa, false = mở khóa.</summary>
    public required bool IsLocked { get; init; }

    [StringLength(ValidationLimits.LockReasonMaxLength)]
    public string? Reason { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsLocked && string.IsNullOrWhiteSpace(Reason))
        {
            yield return new ValidationResult(
                "Vui lòng nhập lý do khóa tài khoản.",
                new[] { nameof(Reason) });
        }
    }
}
