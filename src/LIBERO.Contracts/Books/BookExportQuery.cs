namespace LIBERO.Contracts.Books;

/// <summary>
/// Export kho sách (UC-13 [A4], SDD "GET /api/books/export"). Phản hồi là file tải xuống (không phải JSON):
/// <c>Content-Disposition: attachment</c>, kiểu MIME theo <see cref="Format"/>.
/// </summary>
public sealed class BookExportQuery
{
    public BookExportFormat Format { get; set; } = BookExportFormat.Excel;

    /// <summary>true = áp dụng bộ lọc bên dưới ("theo bộ lọc"); false = toàn bộ kho.</summary>
    public bool ApplyFilters { get; set; }

    public string? Query { get; set; }

    public int? CategoryId { get; set; }

    public BookAvailabilityStatus? Status { get; set; }

    /// <summary>
    /// Các cột cần xuất (UC-13 [A4] "Cột dữ liệu"), giá trị trong <see cref="BookExportColumns"/>.
    /// null/rỗng = tất cả cột.
    /// </summary>
    public IReadOnlyList<string>? Columns { get; set; }
}
