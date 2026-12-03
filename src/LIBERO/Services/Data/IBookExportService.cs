using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Xuất dữ liệu kho sách ra file (UC-13). Hiện hỗ trợ CSV; Excel cần thêm thư viện nên chưa làm.</summary>
public interface IBookExportService
{
    Task<ServiceResult> ExportCsvAsync(IReadOnlyList<Book> books, string path, CancellationToken cancellationToken = default);
}
