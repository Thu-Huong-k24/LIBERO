using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Nhật ký kiểm toán (BR-36): chỉ Admin xem, chỉ đọc (không có thao tác sửa hay xóa).</summary>
public interface IAuditLogService
{
    Task<ServiceResult<PagedResult<AuditLogEntry>>> GetEntriesAsync(AuditQuery query, CancellationToken cancellationToken = default);
}
