using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Users;

/// <summary>
/// Người dùng tự cập nhật hồ sơ (FR-ACC-01: Họ tên, SĐT…). UC-18 liệt kê cả Email và có ngoại lệ [E3]
/// "Email mới đã được dùng" nên Email được thêm (tùy chọn, null = giữ nguyên). Phạm vi cuối cần xác nhận.
/// </summary>
public sealed class UpdateProfileRequest
{
    [StringLength(ValidationLimits.FullNameMaxLength, MinimumLength = 1)]
    public required string FullName { get; init; }

    /// <summary>Email mới; null = không đổi. Trùng → 409 (<c>DUPLICATE_EMAIL</c>, UC-18 [E3], BR-26).</summary>
    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public string? Email { get; init; }

    [StringLength(ValidationLimits.PhoneMaxLength)]
    public string? Phone { get; init; }
}
