
namespace LIBERO.Api.Persistence;

/// <summary>Cập nhật tồn kho dùng chung cho đặt giữ và mượn/trả (BR-09, BR-40).</summary>
internal static class BookStock
{
    /// <summary>
    /// BR-09, BR-40: 0 ≤ AvailableCopies ≤ TotalCopies. Vi phạm nghĩa là dữ liệu đã hỏng → lỗi hệ thống
    /// (rollback transaction), không phải lỗi người dùng.
    /// </summary>
    public static void Apply(BookRecord book, int delta)
    {
        var next = book.AvailableCopies + delta;
        if (next < 0 || next > book.TotalCopies)
            throw new InvalidOperationException(
                $"Vi phạm BR-40: AvailableCopies={next} ngoài khoảng 0..{book.TotalCopies} (BookId={book.BookId}).");
        book.AvailableCopies = next;
    }
}
