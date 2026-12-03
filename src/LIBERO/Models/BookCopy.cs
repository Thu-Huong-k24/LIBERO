namespace LIBERO.Models;

/// <summary>
/// Trạng thái phục vụ của một bản sao vật lý. Bản Hỏng/Mất luôn là <see cref="Unavailable"/> (quyết định D-01):
/// không được tính là khả dụng và không mượn/đặt giữ được.
/// </summary>
public enum CopyStatus
{
    /// <summary>Trên kệ, sẵn sàng cho mượn hoặc đặt giữ.</summary>
    Available,

    /// <summary>Đang được độc giả mượn (có phiếu mượn đang mở).</summary>
    Borrowed,

    /// <summary>Đang giữ cho một đơn đặt giữ còn hiệu lực (BR-04).</summary>
    Reserved,

    /// <summary>Không phục vụ được: hỏng hoặc mất.</summary>
    Unavailable
}

/// <summary>Tình trạng vật lý của bản sao.</summary>
public enum CopyCondition
{
    Good,
    Damaged,
    Lost
}

/// <summary>
/// Một bản sao vật lý của đầu sách. Mỗi bản có mã vạch riêng (BR-19); ISBN thuộc về đầu sách nên không dùng để mượn/trả.
/// </summary>
public sealed class BookCopy
{
    public required string Barcode { get; init; }

    public required string BookId { get; init; }

    public CopyStatus Status { get; set; } = CopyStatus.Available;

    public CopyCondition Condition { get; set; } = CopyCondition.Good;

    /// <summary>Vị trí lưu trữ của bản này (mặc định theo kệ của đầu sách).</summary>
    public string Location { get; set; } = string.Empty;

    public DateTime AcquiredDate { get; init; }

    /// <summary>Ghi chú của thủ thư (vd. lý do hỏng/mất).</summary>
    public string Note { get; set; } = string.Empty;

    public bool IsLendable => Status == CopyStatus.Available;
}
