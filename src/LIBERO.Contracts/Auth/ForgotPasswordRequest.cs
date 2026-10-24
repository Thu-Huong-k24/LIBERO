using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Auth;

/// <summary>Bước 1 khôi phục mật khẩu: gửi OTP tới email (UC-03, BR-31).</summary>
public sealed class ForgotPasswordRequest
{
    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string Email { get; init; }
}
