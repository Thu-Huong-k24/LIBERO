using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Nhật ký kiểm toán (BR-36): chỉ Admin xem, chỉ đọc (không có thao tác sửa hay xóa).</summary>
public interface IAuditLogService
{
    Task<ServiceResult<PagedResult<AuditLogEntry>>> GetEntriesAsync(AuditQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Tùy chọn: dịch vụ cho biết dữ liệu của nó đến từ đâu (vd. "dữ liệu mẫu trong bộ nhớ") để màn hình ghi chú cho người dùng.
/// Tách khỏi <see cref="IAuditLogService"/> để interface đó vẫn chỉ có đúng một thao tác đọc (BR-36).
/// </summary>
public interface IDataSourceInfo
{
    string? SourceNote { get; }
}
