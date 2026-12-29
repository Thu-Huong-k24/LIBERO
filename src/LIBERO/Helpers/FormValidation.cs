using System.Text.RegularExpressions;
using LIBERO.Contracts.Common;

namespace LIBERO.Helpers;

/// <summary>Kiểm tra định dạng đầu vào phía giao diện (không thay thế kiểm tra ở backend).</summary>
public static class FormValidation
{
    private static readonly Regex EmailPattern = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(@"^\d{9,15}$", RegexOptions.Compiled);
    private static readonly Regex IdentityNumberPattern = new(@"^[A-Za-z0-9]+\z", RegexOptions.Compiled);
    private static readonly Regex IsbnPattern = new(@"^(\d{13}|\d{9}[\dXx])\z", RegexOptions.Compiled);
    private static readonly Regex PricePattern = new(@"^(\d+|\d{1,3}(?<sep>[., ])\d{3}(\k<sep>\d{3})*)\z", RegexOptions.Compiled);
    private static readonly Regex OtpPattern = new(@"^\d{6}$", RegexOptions.Compiled);

    public const int MinPasswordLength = 8;

    public static bool IsValidEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var email = value.Trim();
        return email.Length <= ValidationLimits.EmailMaxLength && !email.Contains("..") && EmailPattern.IsMatch(email);
    }

    /// <summary>CCCD hoặc mã thẻ sinh viên: chỉ chữ cái không dấu và chữ số (khớp server).</summary>
    public static bool IsValidIdentityNumber(string? value) => !string.IsNullOrWhiteSpace(value) && IdentityNumberPattern.IsMatch(value.Trim());

    /// <summary>ISBN-10 hoặc ISBN-13, bỏ qua gạch nối và khoảng trắng; không kiểm tra số kiểm (khớp server).</summary>
    public static bool IsValidIsbn(string? value)
        => !string.IsNullOrWhiteSpace(value) && IsbnPattern.IsMatch(value.Replace("-", string.Empty).Replace(" ", string.Empty));

    /// <summary>Số nguyên đồng; dấu phân cách hàng nghìn phải đứng trước đúng 3 chữ số ("12.50" bị từ chối).</summary>
    public static bool IsValidPrice(string? value) => !string.IsNullOrWhiteSpace(value) && PricePattern.IsMatch(value.Trim());

    public static bool IsValidPhone(string? value) => !string.IsNullOrWhiteSpace(value) && PhonePattern.IsMatch(value.Replace(" ", string.Empty));

    public static bool IsValidOtp(string? value) => !string.IsNullOrWhiteSpace(value) && OtpPattern.IsMatch(value.Trim());
}
