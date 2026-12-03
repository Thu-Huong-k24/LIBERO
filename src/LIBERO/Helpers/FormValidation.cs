using System.Text.RegularExpressions;

namespace LIBERO.Helpers;

/// <summary>Kiểm tra định dạng đầu vào phía giao diện (không thay thế kiểm tra ở backend).</summary>
public static class FormValidation
{
    private static readonly Regex EmailPattern = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(@"^\+?\d{9,12}$", RegexOptions.Compiled);
    private static readonly Regex OtpPattern = new(@"^\d{6}$", RegexOptions.Compiled);

    public const int MinPasswordLength = 8;

    public static bool IsValidEmail(string? value) => !string.IsNullOrWhiteSpace(value) && EmailPattern.IsMatch(value.Trim());

    public static bool IsValidPhone(string? value) => !string.IsNullOrWhiteSpace(value) && PhonePattern.IsMatch(value.Replace(" ", string.Empty));

    public static bool IsValidOtp(string? value) => !string.IsNullOrWhiteSpace(value) && OtpPattern.IsMatch(value.Trim());
}
