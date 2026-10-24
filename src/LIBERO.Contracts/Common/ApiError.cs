namespace LIBERO.Contracts.Common;

/// <summary>
/// Thân phản hồi lỗi chuẩn cho mọi mã lỗi 400/401/403/404/409 (BR-41 → BR-45, SDD §4).
/// ĐỀ XUẤT: tài liệu chỉ quy định mã HTTP và nội dung thông báo, chưa quy định hình dạng JSON.
/// </summary>
public sealed class ApiError
{
    /// <summary>Mã HTTP (400, 401, 403, 404, 409).</summary>
    public required int Status { get; init; }

    /// <summary>Thông báo tiếng Việt hiển thị cho người dùng (BR-43, BR-44).</summary>
    public required string Message { get; init; }

    /// <summary>Mã lỗi máy đọc được (tùy chọn). Danh sách mã chưa được tài liệu quy định.</summary>
    public string? Code { get; init; }

    /// <summary>Lỗi theo từng trường nhập liệu (BR-45): tên trường → danh sách thông báo.</summary>
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }
}
