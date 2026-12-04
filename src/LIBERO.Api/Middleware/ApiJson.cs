using System.Text.Encodings.Web;
using System.Text.Json;

namespace LIBERO.Api.Middleware;

/// <summary>
/// Quy ước JSON chung (CONTRACT_MAPPING §3): thuộc tính camelCase; enum là chuỗi PascalCase do
/// <c>[JsonConverter(typeof(JsonStringEnumConverter))]</c> trên từng enum trong Contracts;
/// khóa của <c>FieldErrors</c> giữ nguyên PascalCase như tên trường DTO nên <b>không</b> đặt DictionaryKeyPolicy.
/// </summary>
public static class ApiJson
{
    public static void Apply(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DictionaryKeyPolicy = null;
        options.PropertyNameCaseInsensitive = true;
        // Giữ nguyên tiếng Việt có dấu trong phản hồi JSON (không nhúng vào HTML nên an toàn).
        options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    }
}
