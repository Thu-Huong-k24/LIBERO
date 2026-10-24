namespace LIBERO.Contracts.Admin;

/// <summary>
/// Một dòng nhật ký (UC-15 tab "Audit log": Thời gian, Người dùng, Hành động, Đối tượng; SDD §3.3.13).
/// Chỉ đọc: BR-36 không cho sửa/xóa, nên không có request ghi. Chỉ Admin xem (SDD GET /api/admin/audit-logs).
/// </summary>
public sealed class AuditLogDto
{
    public required long AuditId { get; init; }

    /// <summary>Mã người thực hiện; null nếu do hệ thống (job nền) hoặc đã bị xóa.</summary>
    public string? UserCode { get; init; }

    public string? UserName { get; init; }

    public required string Action { get; init; }

    public string? TargetType { get; init; }

    public string? TargetId { get; init; }

    /// <summary>Chi tiết trước/sau.</summary>
    public string? Detail { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
