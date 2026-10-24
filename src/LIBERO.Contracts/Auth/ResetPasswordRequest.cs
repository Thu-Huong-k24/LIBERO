using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Auth;

/// <summary>Bước 3 khôi phục mật khẩu: đặt mật khẩu mới (SDD SD-02: ResetPassword(email, otp, newPassword)).</summary>
public sealed class ResetPasswordRequest
{
    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string Email { get; init; }

    [RegularExpression(ValidationLimits.OtpPattern)]
    public required string Otp { get; init; }

    [MinLength(ValidationLimits.PasswordMinLength)]
    public required string NewPassword { get; init; }
}
