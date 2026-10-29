using System.Globalization;
using System.Text;

namespace LIBERO.Helpers;

/// <summary>Tìm kiếm văn bản không phân biệt hoa thường và dấu tiếng Việt ("kinh te" khớp "Kinh tế").</summary>
public static class TextSearch
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c == 'đ' || c == 'Đ' ? 'd' : c);
            }
        }

        return builder.ToString().ToLowerInvariant();
    }

    /// <summary>true nếu bất kỳ chuỗi nào trong <paramref name="haystacks"/> chứa từ khóa (rỗng thì luôn khớp).</summary>
    public static bool MatchesAny(string? keyword, params string?[] haystacks)
    {
        var needle = Normalize(keyword);
        if (needle.Length == 0)
        {
            return true;
        }

        return haystacks.Any(h => Normalize(h).Contains(needle, StringComparison.Ordinal));
    }
}
