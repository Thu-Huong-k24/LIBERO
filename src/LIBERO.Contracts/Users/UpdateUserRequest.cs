using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Users;

/// <summary>Admin sửa họ tên / email / vai trò (UC-04 [A2], BR-34).</summary>
public sealed class UpdateUserRequest
{
    [StringLength(ValidationLimits.FullNameMaxLength, MinimumLength = 1)]
    public required string FullName { get; init; }

    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string Email { get; init; }

    public required UserRole Role { get; init; }
}
