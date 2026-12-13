namespace LIBERO.Models;

/// <summary>
/// Đầu sách (thông tin thư mục). Tồn kho KHÔNG nhập tay: mọi con số được tính từ danh sách <see cref="Copies"/>
/// (mỗi phần tử là một bản sao vật lý có mã vạch riêng).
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

    private int? _totalCopies;
    private int? _availableCopies;
    private StockStatus? _stockStatus;

    /// <summary>Các bản sao vật lý (kể cả hỏng/mất, để giữ lịch sử).</summary>
    public List<BookCopy> Copies { get; } = new();

    /// <summary>Tổng số bản sao vật lý (mọi trạng thái).</summary>
    public int TotalCopies
    {
        get => Copies.Count > 0 ? Copies.Count : (_totalCopies ?? 0);
        set
        {
            if (Copies.Count > 0)
                throw new InvalidOperationException("Không thể gán TotalCopies khi Book.Copies đã có phần tử.");
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _totalCopies = value;
        }
    }

    /// <summary>Bản sao khả dụng cho mượn/đặt giữ (chỉ trạng thái Available).</summary>
    public int AvailableCopies
    {
        get => Copies.Count > 0 ? Copies.Count(c => c.Status == CopyStatus.Available) : (_availableCopies ?? 0);
        set
        {
            if (Copies.Count > 0)
                throw new InvalidOperationException("Không thể gán AvailableCopies khi Book.Copies đã có phần tử.");
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _availableCopies = value;
        }
    }

    public int BorrowedCopies => Copies.Count(c => c.Status == CopyStatus.Borrowed);

    public int ReservedCopies => Copies.Count(c => c.Status == CopyStatus.Reserved);

    /// <summary>Bản hỏng hoặc mất (Unavailable).</summary>
    public int UnavailableCopies => Copies.Count(c => c.Status == CopyStatus.Unavailable);

    public int DamagedCopies => Copies.Count(c => c.Condition == CopyCondition.Damaged);

    public int LostCopies => Copies.Count(c => c.Condition == CopyCondition.Lost);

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

    /// <summary>Độc giả hiện tại có được phép viết đánh giá cho sách này không (BR-10); null khi không rõ hoặc vai trò khác Reader.</summary>
    public bool? CanReview { get; set; }

    /// <summary>Quy tắc BR-08: hơn 3 bản = sẵn sàng, 1 đến 3 = còn ít, 0 = hết sách (hoặc theo server).</summary>
    public StockStatus StockStatus
    {
        get => Copies.Count > 0
            ? ComputeStockStatus(AvailableCopies)
            : (_stockStatus ?? ComputeStockStatus(AvailableCopies));
        set
        {
            if (Copies.Count > 0)
                throw new InvalidOperationException("Không thể gán StockStatus khi Book.Copies đã có phần tử.");
            _stockStatus = value;
        }
    }

    private static StockStatus ComputeStockStatus(int available) => available switch
    {
        > 3 => StockStatus.Available,
        > 0 => StockStatus.Limited,
        _ => StockStatus.Unavailable
    };
}
