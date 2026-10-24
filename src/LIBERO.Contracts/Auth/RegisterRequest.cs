using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Auth;

/// <summary>Độc giả tự đăng ký (UC-02, BR-26, BR-27). Trường "Nhập lại mật khẩu" do client kiểm tra.</summary>
public sealed class RegisterRequest
{
    [StringLength(ValidationLimits.FullNameMaxLength, MinimumLength = 1)]
    public required string FullName { get; init; }

    [EmailAddress]
    [StringLength(ValidationLimits.EmailMaxLength)]
    public required string Email { get; init; }

    [StringLength(ValidationLimits.PhoneMaxLength)]
    public string? Phone { get; init; }

    /// <summary>Số CCCD / thẻ sinh viên (UC-02 bước 2).</summary>
    [StringLength(ValidationLimits.IdentityNumberMaxLength, MinimumLength = 1)]
    public required string IdentityNumber { get; init; }

    [MinLength(ValidationLimits.PasswordMinLength)]
    public required string Password { get; init; }
}
