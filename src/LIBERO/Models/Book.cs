namespace LIBERO.Models;

/// <summary>
/// Đầu sách (thông tin thư mục + tồn kho tổng hợp). Giai đoạn này chưa có thực thể BookCopy (xem quyết định dự án):
/// số bản sao chỉ là tổng/khả dụng.
/// </summary>
public sealed class Book
{
    public required string Id { get; set; }
    public required string Title { get; set; }
    public required string Author { get; set; }
    public required string Isbn { get; set; }
    public required string Category { get; set; }
    public string Publisher { get; set; } = string.Empty;
    public int Year { get; set; }

    /// <summary>Tổng số bản sao của đầu sách.</summary>
    public int TotalCopies { get; set; }

    /// <summary>Số bản sao đang khả dụng (tính từ kho và phiếu mượn ở bản thật).</summary>
    public int AvailableCopies { get; set; }

    /// <summary>Vị trí trên kệ, vd. "Tầng 3 · A2".</summary>
    public string Shelf { get; set; } = string.Empty;

    public string CallNumber { get; set; } = string.Empty;

    /// <summary>Điểm đánh giá trung bình (1 - 5).</summary>
    public double Rating { get; set; }

    /// <summary>Giá sách (VND), dùng tính đền bù khi mất/hỏng.</summary>
    public decimal Price { get; set; }

    public string Description { get; set; } = string.Empty;

    public BookCoverStyle CoverStyle { get; set; } = BookCoverStyle.Generic;

    /// <summary>Đường dẫn ảnh bìa do người dùng tải lên (nếu có); null thì dùng bìa thiết kế sẵn.</summary>
    public string? CoverImagePath { get; set; }

    /// <summary>Quy tắc BR-08: hơn 3 bản = sẵn sàng, 1 đến 3 = còn ít, 0 = hết sách.</summary>
    public StockStatus StockStatus => AvailableCopies switch
    {
        > 3 => StockStatus.Available,
        > 0 => StockStatus.Limited,
        _ => StockStatus.Unavailable
    };
}
