using System.Globalization;
using System.Text;

namespace LIBERO.Api.Persistence;

/// <summary>
/// Chuẩn hóa văn bản không phân biệt hoa/thường và dấu tiếng Việt (FR-CAT-01, D-30),
/// dùng để sinh cột <c>books.search_text</c> và chuẩn hóa từ khóa tìm kiếm.
/// </summary>
public static class TextNormalizer
{
    public const int BookSearchTextMaxLength = 1000;

    /// <summary>Bỏ dấu tiếng Việt (kể cả đ/Đ → d), hạ chữ thường và thu gọn khoảng trắng.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var previousWasSpace = false;

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;

            var mapped = ch switch
            {
                'đ' or 'Đ' => 'd',
                _ => char.ToLowerInvariant(ch)
            };

            if (char.IsWhiteSpace(mapped))
            {
                if (!previousWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                    previousWasSpace = true;
                }
            }
            else
            {
                builder.Append(mapped);
                previousWasSpace = false;
            }
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>Chuẩn hóa ISBN/mã định danh: bỏ dấu gạch nối và khoảng trắng, hạ chữ thường.</summary>
    public static string NormalizeIsbn(string? isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn))
            return string.Empty;

        var builder = new StringBuilder(isbn.Length);
        foreach (var ch in isbn)
        {
            if (ch == '-' || char.IsWhiteSpace(ch))
                continue;
            builder.Append(char.ToLowerInvariant(ch));
        }
        return builder.ToString();
    }

    /// <summary>
    /// Ghép các trường tra cứu của đầu sách (tên sách, danh sách tác giả, ISBN có/không gạch, ký hiệu)
    /// thành chuỗi chuẩn hóa cho cột <c>books.search_text</c> (tối đa 1000 ký tự).
    /// </summary>
    public static string BuildBookSearchText(string title, string isbn, string? authorName = null, string? callNumber = null)
        => BuildBookSearchText(title, isbn, authorName is null ? null : [authorName], callNumber);

    /// <inheritdoc cref="BuildBookSearchText(string, string, string?, string?)"/>
    public static string BuildBookSearchText(
        string title,
        string isbn,
        IEnumerable<string?>? authorNames,
        string? callNumber = null)
    {
        var parts = new List<string>(6);
        AddUnique(parts, Normalize(title));

        if (authorNames is not null)
        {
            foreach (var authorName in authorNames)
                AddUnique(parts, Normalize(authorName));
        }

        AddUnique(parts, Normalize(isbn));
        AddUnique(parts, NormalizeIsbn(isbn));
        AddUnique(parts, Normalize(callNumber));

        var joined = string.Join(' ', parts);
        return joined.Length <= BookSearchTextMaxLength
            ? joined
            : joined[..BookSearchTextMaxLength].TrimEnd();
    }

    /// <summary>Escape ký tự đặc biệt của toán tử LIKE trong PostgreSQL (<c>\</c>, <c>%</c>, <c>_</c>).</summary>
    public static string EscapeLikePattern(string value)
        => value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static void AddUnique(List<string> list, string item)
    {
        if (item.Length > 0 && !list.Contains(item, StringComparer.Ordinal))
            list.Add(item);
    }
}
