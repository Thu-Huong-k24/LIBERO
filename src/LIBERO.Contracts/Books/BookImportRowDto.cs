using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Một dòng file import (BR-23: cột ISBN, Tên sách, Tác giả, Thể loại, Số bản). Dùng cho kết quả xem trước
/// và cho danh sách dòng hợp lệ khi commit (SD-08: CommitImport(validRows)).
/// </summary>
public sealed class BookImportRowDto
{
    /// <summary>Số dòng trong file (tính cả tiêu đề hay không: chờ BE thống nhất).</summary>
    public required int RowNumber { get; init; }

    public string? Isbn { get; init; }

    public string? Title { get; init; }

    public string? AuthorName { get; init; }

    public string? CategoryName { get; init; }

    public int? CopyCount { get; init; }

    /// <summary>
    /// Cột tùy chọn "Mã vạch bắt đầu" (BR-23 chỉ bắt buộc 5 cột; BR-19 cần mã bắt đầu để sinh barcode).
    /// Thiếu → server tự sinh (PROVISIONAL, quyết định D-25).
    /// </summary>
    [StringLength(ValidationLimits.BarcodeMaxLength)]
    public string? StartBarcode { get; init; }

    /// <summary>Dòng hợp lệ ("Hợp lệ") hay lỗi (ví dụ thiếu ISBN) — UC-13 [A3], [E5].</summary>
    public required bool IsValid { get; init; }

    /// <summary>Lý do lỗi, null nếu hợp lệ.</summary>
    public string? Error { get; init; }
}
