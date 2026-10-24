using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Trạng thái hiển thị của đầu sách suy ra từ số bản khả dụng N (BR-08):
/// N &gt; 3 → Available; 1 ≤ N ≤ 3 → Limited; N = 0 → Unavailable.
/// Server tính; client không tự suy ra.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BookAvailabilityStatus
{
    Available,
    Limited,
    Unavailable
}
