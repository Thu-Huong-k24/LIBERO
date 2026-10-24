using System.ComponentModel.DataAnnotations;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Bước xác nhận nhập (SDD "POST /api/books/import?mode=commit", SD-08: CommitImport(validRows)).
/// Hình dạng body SDD chưa ghi rõ — ĐỀ XUẤT: gửi lại các dòng hợp lệ của bước xem trước; server kiểm tra lại.
/// </summary>
public sealed class BookImportCommitRequest
{
    [MinLength(1)]
    public required IReadOnlyList<BookImportRowDto> Rows { get; init; }
}
