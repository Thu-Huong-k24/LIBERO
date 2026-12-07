namespace LIBERO.Models;

/// <summary>Dữ liệu biểu mẫu Thêm / Sửa sách (UC-13). Copies: số bản nhập (thêm mới) hoặc số bản nhập thêm (sửa).</summary>
public sealed record BookDraft(
    string Title,
    string Author,
    string Isbn,
    string Category,
    string Publisher,
    int Year,
    decimal Price,
    string CallNumber,
    string Shelf,
    string Description,
    int Copies,
    string? CoverImagePath,
    string? StartBarcode = null);
