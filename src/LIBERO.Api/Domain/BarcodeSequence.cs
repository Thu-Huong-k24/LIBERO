using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace LIBERO.Api.Domain;

/// <summary>
/// Sinh dãy mã vạch liên tiếp từ mã bắt đầu (BR-19, D-25): tăng cụm chữ số cuối và giữ độ dài tối thiểu
/// (ví dụ <c>LB-000123</c> → <c>LB-000124</c>). Không có cụm chữ số thì trả lỗi để API báo 400 <c>FieldErrors.StartBarcode</c>.
/// </summary>
public static partial class BarcodeSequence
{
    [GeneratedRegex(@"(\d+)(?!.*\d)")]
    private static partial Regex TrailingDigitsPattern();

    /// <summary>Số bản sao tối đa cho một lần nhập (D-36, Provisional): chặn cấp phát bộ nhớ theo số do client gửi.</summary>
    public const int MaxCount = 1000;

    public static string CountOutOfRangeMessage => $"Số bản nhập phải từ 1 đến {MaxCount}.";

    public static bool TryGenerate(
        string? startBarcode,
        int count,
        int maxLength,
        out IReadOnlyList<string> barcodes,
        out string? error)
    {
        barcodes = Array.Empty<string>();
        error = null;

        if (count is < 1 or > MaxCount)
        {
            error = CountOutOfRangeMessage;
            return false;
        }

        var trimmed = startBarcode?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            error = "Nhập mã vạch bắt đầu.";
            return false;
        }

        var match = TrailingDigitsPattern().Match(trimmed);
        if (!match.Success)
        {
            error = "Mã vạch bắt đầu phải chứa cụm chữ số ở cuối để sinh dãy liên tiếp.";
            return false;
        }

        var prefix = trimmed[..match.Index];
        var digits = match.Value;
        var suffix = trimmed[(match.Index + match.Length)..];
        var startNumber = BigInteger.Parse(digits, CultureInfo.InvariantCulture);

        var lastNumber = startNumber + (count - 1);
        var lastDigits = lastNumber.ToString(CultureInfo.InvariantCulture).PadLeft(digits.Length, '0');
        if (prefix.Length + lastDigits.Length + suffix.Length > maxLength)
        {
            error = $"Mã vạch sinh ra vượt quá {maxLength} ký tự.";
            return false;
        }

        var generated = new string[count];
        for (var i = 0; i < count; i++)
        {
            var numberText = (startNumber + i).ToString(CultureInfo.InvariantCulture).PadLeft(digits.Length, '0');
            generated[i] = string.Concat(prefix, numberText, suffix);
        }

        barcodes = generated;
        return true;
    }
}
