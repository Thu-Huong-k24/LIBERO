namespace LIBERO.Models;

/// <summary>Bản sao vừa quét kèm đầu sách của nó, dùng làm một dòng trong phiếu mượn và các bảng thủ thư.</summary>
public sealed record ScannedCopy(BookCopy Copy, Book Book)
{
    public string Barcode => Copy.Barcode;
    public string Title => Book.Title;
    public string Author => Book.Author;
    public string Isbn => Book.Isbn;
    public string CallNumber => Book.CallNumber;
    public BookCoverStyle CoverStyle => Book.CoverStyle;
    public string? CoverImagePath => Book.CoverImagePath;
}
