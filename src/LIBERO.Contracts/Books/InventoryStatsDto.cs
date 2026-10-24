namespace LIBERO.Contracts.Books;

/// <summary>
/// Bốn thẻ thống kê đầu màn hình Quản lý kho sách (UC-13 bước 2, FR-BOOK-01):
/// Tổng bản sao, Khả dụng, Đang mượn/giữ, Hỏng/Mất.
/// Route `GET /api/books/inventory/stats` do contract đề xuất (Provisional, quyết định D-07).
/// </summary>
public sealed class InventoryStatsDto
{
    public required int TotalCopies { get; init; }

    public required int AvailableCopies { get; init; }

    /// <summary>Bản sao ở trạng thái Borrowed hoặc Reserved.</summary>
    public required int BorrowedOrReservedCopies { get; init; }

    /// <summary>Bản sao đã trả với tình trạng Damaged (BR-18: chuyển Withdrawn, không cộng lại tồn khả dụng).</summary>
    public required int DamagedCopies { get; init; }

    /// <summary>Bản sao đã trả với tình trạng Lost (BR-18). Prototype hiển thị "Hỏng / Mất" là hai số.</summary>
    public required int LostCopies { get; init; }
}
