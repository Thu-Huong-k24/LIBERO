namespace LIBERO.Contracts.Books;

/// <summary>
/// Kết quả tra cứu của thủ thư. Tra theo ISBN: chỉ có <see cref="Book"/> (tự điền thư mục, BR-20).
/// Tra theo Barcode: có cả <see cref="Copy"/> (bản sao + tồn kho, SDD SD-05). Tra theo ISBN với ForCheckout: có
/// <see cref="Copy"/> là bản sao server chọn để cho mượn. Không tìm thấy → 404.
/// </summary>
public sealed class BookLookupResultDto
{
    public required BookDetailDto Book { get; init; }

    public BookCopyDto? Copy { get; init; }
}
