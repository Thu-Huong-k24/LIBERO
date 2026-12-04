using System.Text.RegularExpressions;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LIBERO.Api.Middleware;

/// <summary>
/// <c>InvalidModelStateResponseFactory</c>: 400 + <see cref="ApiError.FieldErrors"/> (BR-45).
/// Khóa là tên trường PascalCase như DTO để FE hiển thị cạnh ô nhập. Lỗi không gắn được với trường nào
/// (thân rỗng, JSON hỏng) dùng khóa <see cref="BodyKey"/>.
/// </summary>
public static partial class ModelStateErrorFactory
{
    public const string BodyKey = "Body";

    [GeneratedRegex(@"missing required properties(?: including)?: (?<names>.+?)\.?$", RegexOptions.IgnoreCase)]
    private static partial Regex MissingRequiredRegex();

    [GeneratedRegex("'(?<name>[^']+)'")]
    private static partial Regex QuotedNameRegex();

    /// <summary>Thông báo kỹ thuật của System.Text.Json: "... Path: $.role | LineNumber: 0 | BytePositionInLine: 40."</summary>
    [GeneratedRegex(@"Path: .*\| LineNumber: \d+ \| BytePositionInLine: \d+")]
    private static partial Regex JsonPositionRegex();

    public static IActionResult Create(ActionContext context)
    {
        // Tham số nhận thân request (vd. "request"): khi thân hỏng, MVC thêm lỗi "bắt buộc" gây nhiễu cho khóa này.
        var bodyParameters = context.ActionDescriptor.Parameters
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Body)
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var bodyParameterEntries = new List<ModelStateEntry>();

        foreach (var (key, entry) in context.ModelState)
        {
            if (entry.ValidationState != ModelValidationState.Invalid) continue;

            if (bodyParameters.Contains(key))
            {
                bodyParameterEntries.Add(entry);
                continue;
            }

            foreach (var error in entry.Errors)
            {
                if (error.Exception is { } ex)
                    AddFromMessage(errors, key, ex.InnerException?.Message ?? ex.Message, fromException: true);
                else
                    AddFromMessage(errors, key, error.ErrorMessage, fromException: false);
            }
        }

        if (errors.Count == 0)
        {
            foreach (var entry in bodyParameterEntries)
                foreach (var error in entry.Errors)
                    Add(errors, BodyKey, string.IsNullOrWhiteSpace(error.ErrorMessage) ? ApiMessages.ValidationFailed : error.ErrorMessage);
        }

        if (errors.Count == 0) Add(errors, BodyKey, ApiMessages.ValidationFailed);

        var body = new ApiError
        {
            Status = StatusCodes.Status400BadRequest,
            Message = ApiMessages.ValidationFailed,
            Code = ApiErrorCodes.ValidationFailed,
            FieldErrors = errors.ToDictionary(p => p.Key, p => p.Value.ToArray())
        };
        return new BadRequestObjectResult(body);
    }

    /// <summary>
    /// Khóa ModelState → tên trường PascalCase. Bỏ tiền tố JSON path "$." và viết hoa chữ đầu mỗi đoạn
    /// ("items[0].bookCopyId" → "Items[0].BookCopyId"). Khóa rỗng hoặc "$" → <see cref="BodyKey"/>.
    /// </summary>
    public static string NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return BodyKey;
        if (key == "$") return BodyKey;
        if (key.StartsWith("$.", StringComparison.Ordinal)) key = key[2..];

        var chars = key.ToCharArray();
        var atSegmentStart = true;
        for (var i = 0; i < chars.Length; i++)
        {
            if (atSegmentStart && char.IsLetter(chars[i])) chars[i] = char.ToUpperInvariant(chars[i]);
            atSegmentStart = chars[i] == '.';
        }
        return new string(chars);
    }

    /// <summary>
    /// Thông báo gốc của System.Text.Json là tiếng Anh kỹ thuật (kèm vị trí byte): không trả cho người dùng.
    /// DataAnnotations/binding đã có thông báo tiếng Việt thì giữ nguyên.
    /// </summary>
    private static void AddFromMessage(
        Dictionary<string, List<string>> errors, string key, string message, bool fromException)
    {
        var normalized = NormalizeKey(key);
        var prefix = normalized == BodyKey ? "" : normalized + ".";

        var match = MissingRequiredRegex().Match(message);
        if (match.Success)
        {
            // DTO dùng `required`: thiếu trường là lỗi deserialize, tách thành lỗi theo từng trường.
            var names = QuotedNameRegex().Matches(match.Groups["names"].Value).Select(m => m.Groups["name"].Value).ToList();
            if (names.Count > 0)
            {
                foreach (var name in names)
                {
                    var field = NormalizeKey(name);
                    Add(errors, prefix + field, string.Format(ApiMessages.RequiredField, field));
                }
                return;
            }
        }

        if (JsonPositionRegex().IsMatch(message) || message.StartsWith("JSON deserialization", StringComparison.Ordinal))
        {
            Add(errors, normalized, normalized == BodyKey ? ApiMessages.MalformedBody : ApiMessages.InvalidValue);
            return;
        }

        // Thông báo của ngoại lệ không nhận dạng được có thể chứa tên kiểu/chi tiết nội bộ: không trả cho client.
        Add(errors, normalized, fromException || string.IsNullOrWhiteSpace(message) ? ApiMessages.InvalidValue : message);
    }

    private static void Add(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var list)) errors[key] = list = [];
        if (!list.Contains(message)) list.Add(message);
    }
}
