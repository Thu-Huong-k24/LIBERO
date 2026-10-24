namespace LIBERO.Contracts.Reservations;

/// <summary>
/// Đơn đặt giữ sách. Dùng cho độc giả ("Sách đã đặt giữ", UC-07) và thủ thư (UC-16: Mã, Độc giả, Sách, Còn lại, Trạng thái).
/// "Còn lại" = ExpirationDate − now, client tự tính.
/// </summary>
public sealed class ReservationDto
{
    public required int ReservationId { get; init; }

    /// <summary>Mã hiển thị, ví dụ "RS-1042" (UC-06 bước 6).</summary>
    public required string ReservationCode { get; init; }

    public required int BookId { get; init; }

    public required string BookTitle { get; init; }

    public string? CoverImageUrl { get; init; }

    public required string ReaderUserCode { get; init; }

    public required string ReaderName { get; init; }

    /// <summary>Barcode bản sao được giữ chỗ khi tạo đơn (SDD Reservations.BookCopyId).</summary>
    public string? CopyBarcode { get; init; }

    public required DateTimeOffset ReservedAt { get; init; }

    /// <summary>= ReservedAt + 72 giờ (BR-04, ReserveHours).</summary>
    public required DateTimeOffset ExpirationDate { get; init; }

    public required ReservationStatus Status { get; init; }

    /// <summary>Thời điểm thủ thư xác nhận/từ chối (BR-14).</summary>
    public DateTimeOffset? ProcessedAt { get; init; }
}
