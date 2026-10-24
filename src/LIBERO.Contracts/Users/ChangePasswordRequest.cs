using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Users;

/// <summary>
/// Đổi mật khẩu (FR-ACC-02). Việc "nhập lại phải khớp" (BR-27) do client kiểm tra,
/// nên contract không có trường xác nhận.
/// </summary>
public sealed class ChangePasswordRequest
{
    public required string CurrentPassword { get; init; }

    [MinLength(ValidationLimits.PasswordMinLength)]
    public required string NewPassword { get; init; }
}
