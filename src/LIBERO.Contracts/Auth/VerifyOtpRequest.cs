using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Auth;

/// <summary>Bước 2 khôi phục mật khẩu: xác thực OTP 6 chữ số, hiệu lực 5 phút (BR-31).</summary>
public sealed class VerifyOtpRequest
{
    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string Email { get; init; }

    [RegularExpression(ValidationLimits.OtpPattern)]
    public required string Otp { get; init; }
}
