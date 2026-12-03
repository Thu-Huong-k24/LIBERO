namespace LIBERO.Models;

/// <summary>Nhóm hành động trong nhật ký kiểm toán (BR-36).</summary>
public enum AuditCategory
{
    Account,
    Config,
    Borrowing,
    Inventory,
    Reservation,
    Security
}

/// <summary>
/// Một dòng nhật ký kiểm toán (BR-36): chỉ đọc, chỉ quản trị viên xem. Ở giai đoạn giao diện đây là dữ liệu mẫu trong bộ nhớ,
/// không phải bản ghi được máy chủ lưu bền vững.
/// </summary>
public sealed record AuditLogEntry(
    string Id,
    DateTime Time,
    string ActorId,
    string ActorName,
    AuditCategory Category,
    string Action,
    string Target,
    string Detail,
    bool Success = true);
