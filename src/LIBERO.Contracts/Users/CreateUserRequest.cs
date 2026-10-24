using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Users;

/// <summary>Admin tạo tài khoản (BR-33, UC-04 [A1]). Mã người dùng do server tự sinh theo vai trò.</summary>
public sealed class CreateUserRequest
{
    [StringLength(ValidationLimits.FullNameMaxLength, MinimumLength = 1)]
    public required string FullName { get; init; }

    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string Email { get; init; }

    public required UserRole Role { get; init; }

    /// <summary>Mật khẩu tạm thời, tối thiểu 8 ký tự (BR-33, BR-27). Chỉ dùng cho request này.</summary>
    [MinLength(ValidationLimits.PasswordMinLength)]
    public required string TemporaryPassword { get; init; }

    /// <summary>Tùy chọn "Gửi email kích hoạt" (BR-33).</summary>
    public bool SendActivationEmail { get; init; }
}
