using System.Globalization;

namespace LIBERO.Services.Api;

/// <summary>
/// Quy ước đổi id giữa giao diện và API: UI dùng <c>string</c> (model <c>LIBERO.Models</c>), Contracts dùng <c>int</c> dương.
/// Adapter luôn đi qua đây; id không hợp lệ phải thành <c>ServiceResult.Fail</c>, không được thành 500 hay chuyển thành 0.
/// </summary>
public static class ApiIds
{
    public static string ToUi(int id) => id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Chỉ nhận chuỗi toàn chữ số, > 0, vừa <see cref="int"/>. Không nhận dấu, khoảng trắng, số thập phân.</summary>
    public static bool TryToApi(string? id, out int value)
        => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

    /// <exception cref="FormatException">Id không hợp lệ.</exception>
    public static int ToApi(string? id)
        => TryToApi(id, out var value) ? value : throw new FormatException($"'{id}' không phải mã hợp lệ.");
}
