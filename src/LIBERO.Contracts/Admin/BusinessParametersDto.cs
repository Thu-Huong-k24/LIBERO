namespace LIBERO.Contracts.Admin;

/// <summary>Tham số nghiệp vụ hiện hành (UC-15 tab "Tham số nghiệp vụ", BR-35). Mặc định: 5 / 14 / 5.000 / 72.</summary>
public sealed class BusinessParametersDto
{
    /// <summary>MaxBooks — số sách mượn tối đa cùng lúc (BR-01).</summary>
    public required int MaxBooks { get; init; }

    /// <summary>LoanDays — số ngày mượn mặc định (BR-02).</summary>
    public required int LoanDays { get; init; }

    /// <summary>FineRate — đơn giá phạt quá hạn, VNĐ/cuốn/ngày (BR-05).</summary>
    public required decimal FineRate { get; init; }

    /// <summary>ReserveHours — giờ giữ chỗ (BR-04).</summary>
    public required int ReserveHours { get; init; }
}
