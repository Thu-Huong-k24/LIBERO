namespace LIBERO.Contracts.Books;

/// <summary>
/// Giá trị hợp lệ cho <see cref="BookExportQuery.Columns"/>. Lấy từ hộp thoại "Xuất dữ liệu kho sách" của prototype
/// (Tên sách, ISBN, Thể loại, Tổng bản, Khả dụng, Vị trí).
/// </summary>
public static class BookExportColumns
{
    public const string Title = "title";
    public const string Isbn = "isbn";
    public const string Category = "category";
    public const string TotalCopies = "totalCopies";
    public const string AvailableCopies = "availableCopies";
    public const string ShelfLocation = "shelfLocation";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Title, Isbn, Category, TotalCopies, AvailableCopies, ShelfLocation
    };
}
