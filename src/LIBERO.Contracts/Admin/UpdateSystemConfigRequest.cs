using System.ComponentModel.DataAnnotations;

namespace LIBERO.Contracts.Admin;

/// <summary>
/// Cập nhật cấu hình (SDD "PUT /api/admin/config": "Cập nhật tham số / SMTP"). Hai tab của UC-15 lưu độc lập
/// nên mỗi phần là tùy chọn; phần null = không đổi. Phải có ít nhất một phần. Phản hồi: <see cref="SystemConfigDto"/>.
/// </summary>
public sealed class UpdateSystemConfigRequest : IValidatableObject
{
    public UpdateBusinessParametersRequest? Business { get; init; }

    public UpdateSmtpSettingsRequest? Smtp { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Business is null && Smtp is null)
        {
            yield return new ValidationResult(
                "Cần có ít nhất một nhóm cấu hình để cập nhật.",
                new[] { nameof(Business), nameof(Smtp) });
        }
    }
}
