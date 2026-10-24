namespace LIBERO.Contracts.Books;

/// <summary>
/// Kết quả bước xem trước (SDD "POST /api/books/import?mode=preview", body multipart có file — không có DTO request).
/// Chưa ghi dữ liệu (BR-23: hiển thị kết quả từng dòng trước khi nhập).
/// </summary>
public sealed class BookImportPreviewDto
{
    public required int TotalRows { get; init; }

    public required int ValidRows { get; init; }

    public required int InvalidRows { get; init; }

    public required IReadOnlyList<BookImportRowDto> Rows { get; init; }
}
