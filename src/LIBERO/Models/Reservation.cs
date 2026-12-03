namespace LIBERO.Models;

public enum ReservationStatus
{
    /// <summary>Đã đặt, đang chờ thủ thư xác nhận.</summary>
    Pending,

    /// <summary>Thủ thư đã xác nhận, đang giữ sách tại quầy.</summary>
    Confirmed,

    /// <summary>Độc giả hoặc thủ thư đã hủy.</summary>
    Cancelled,

    /// <summary>Quá 72 giờ không đến nhận, tự động hủy (BR-04).</summary>
    Expired,

    /// <summary>Thủ thư từ chối đơn; sách trả về kho (BR-09).</summary>
    Rejected,

    /// <summary>Độc giả đã đến nhận: đơn được dùng để lập phiếu mượn (BR-13).</summary>
    Completed
}

/// <summary>Đơn đặt giữ sách của độc giả (giữ 72 giờ theo BR-04).</summary>
public sealed class Reservation
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required Book Book { get; init; }

    /// <summary>Họ tên độc giả (hiển thị trong hàng đợi của thủ thư).</summary>
    public string UserName { get; init; } = string.Empty;
    /// <summary>Mã vạch bản sao đang được giữ cho đơn này (trạng thái Reserved). Rỗng khi đơn đã kết thúc.</summary>
    public string CopyBarcode { get; set; } = string.Empty;

    public DateTime RequestedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    public ReservationStatus Status { get; set; }

    /// <summary>Đơn còn hiệu lực (chờ xác nhận hoặc đã xác nhận) nên độc giả có thể hủy.</summary>
    public bool IsActive => Status is ReservationStatus.Pending or ReservationStatus.Confirmed;
}
