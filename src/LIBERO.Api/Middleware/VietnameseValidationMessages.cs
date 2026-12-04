using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace LIBERO.Api.Middleware;

/// <summary>
/// DTO trong Contracts dùng DataAnnotations không có <c>ErrorMessage</c> nên mặc định ra tiếng Anh. Contracts không
/// đổi (cần tăng version), nên API gán thông báo tiếng Việt cho các thuộc tính chưa có thông báo riêng (BR-45).
/// </summary>
public sealed class VietnameseValidationMetadataProvider : IValidationMetadataProvider
{
    // Một số attribute (vd. EmailAddress) trả về thông báo tiếng Anh mặc định ngay cả khi chưa đặt ErrorMessage,
    // nên "chưa có thông báo riêng" = null hoặc đúng bằng thông báo mặc định của một instance mới.
    private static readonly HashSet<string> EnglishDefaults = new[]
    {
        new RequiredAttribute().ErrorMessage,
        new StringLengthAttribute(1).ErrorMessage,
        new MinLengthAttribute(1).ErrorMessage,
        new MaxLengthAttribute(1).ErrorMessage,
        new RangeAttribute(1, 2).ErrorMessage,
        new EmailAddressAttribute().ErrorMessage,
        new RegularExpressionAttribute(".").ErrorMessage,
        new CompareAttribute("x").ErrorMessage,
        new PhoneAttribute().ErrorMessage,
        new UrlAttribute().ErrorMessage
    }.Where(m => m is not null).Select(m => m!).ToHashSet(StringComparer.Ordinal);

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var item in context.ValidationMetadata.ValidatorMetadata)
        {
            if (item is not ValidationAttribute attribute) continue;
            if (attribute.ErrorMessageResourceName is not null) continue;
            if (attribute.ErrorMessage is not null && !EnglishDefaults.Contains(attribute.ErrorMessage)) continue;

            // Tham số: {0} tên trường; StringLength {1}=tối đa {2}=tối thiểu; Range {1}=nhỏ nhất {2}=lớn nhất.
            attribute.ErrorMessage = attribute switch
            {
                RequiredAttribute => "Trường {0} là bắt buộc.",
                StringLengthAttribute { MinimumLength: > 0 } => "Trường {0} phải dài từ {2} đến {1} ký tự.",
                StringLengthAttribute => "Trường {0} không được dài quá {1} ký tự.",
                MinLengthAttribute => "Trường {0} phải có ít nhất {1} ký tự.",
                MaxLengthAttribute => "Trường {0} không được dài quá {1} ký tự.",
                RangeAttribute => "Trường {0} phải nằm trong khoảng từ {1} đến {2}.",
                EmailAddressAttribute => "Trường {0} không phải địa chỉ email hợp lệ.",
                RegularExpressionAttribute => "Trường {0} không đúng định dạng.",
                CompareAttribute => "Trường {0} không khớp với trường {1}.",
                PhoneAttribute => "Trường {0} không phải số điện thoại hợp lệ.",
                UrlAttribute => "Trường {0} không phải đường dẫn hợp lệ.",
                _ => null
            };
        }
    }

    /// <summary>Thông báo tiếng Việt cho lỗi binding (query string, route, kiểu dữ liệu).</summary>
    public static void ConfigureBindingMessages(DefaultModelBindingMessageProvider p)
    {
        p.SetValueIsInvalidAccessor(_ => ApiMessages.InvalidValue);
        p.SetAttemptedValueIsInvalidAccessor((value, field) => $"Giá trị '{value}' không hợp lệ cho trường {field}.");
        p.SetUnknownValueIsInvalidAccessor(field => $"Giá trị không hợp lệ cho trường {field}.");
        p.SetValueMustBeANumberAccessor(field => $"Trường {field} phải là một số.");
        p.SetNonPropertyValueMustBeANumberAccessor(() => "Giá trị phải là một số.");
        p.SetValueMustNotBeNullAccessor(field => $"Trường {field} là bắt buộc.");
        p.SetMissingBindRequiredValueAccessor(field => $"Trường {field} là bắt buộc.");
        p.SetMissingKeyOrValueAccessor(() => "Cần có giá trị.");
        p.SetMissingRequestBodyRequiredValueAccessor(() => "Cần gửi kèm nội dung yêu cầu.");
    }
}
