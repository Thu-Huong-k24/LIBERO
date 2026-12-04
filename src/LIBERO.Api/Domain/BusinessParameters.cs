namespace LIBERO.Api.Domain;

/// <summary>
/// Tham số nghiệp vụ đọc từ SystemConfigs tại thời điểm giao dịch (BR-35, SRS 4.4): giá trị mới có hiệu lực cho
/// giao dịch sau, không áp dụng hồi tố. Domain không giữ trạng thái toàn cục; luôn nhận tham số này từ ngoài.
/// </summary>
public sealed record BusinessParameters
{
    /// <summary>BR-01: số cuốn mượn tối đa cùng lúc.</summary>
    public int MaxBooks { get; init; } = 5;

    /// <summary>BR-02: số ngày mượn.</summary>
    public int LoanDays { get; init; } = 14;

    /// <summary>BR-05: phạt mỗi cuốn mỗi ngày quá hạn (VNĐ).</summary>
    public decimal FineRate { get; init; } = 5000m;

    /// <summary>BR-04: số giờ giữ sách tại quầy.</summary>
    public int ReserveHours { get; init; } = 72;

    /// <summary>BR-03: mỗi lần gia hạn thêm 7 ngày (hằng số nghiệp vụ, không cấu hình).</summary>
    public const int RenewDays = 7;

    /// <summary>BR-03, BR-40: mỗi lượt mượn gia hạn tối đa 1 lần.</summary>
    public const int MaxRenewals = 1;

    /// <summary>BR-06: phí xử lý khi làm hỏng/mất sách (VNĐ), cộng với 100% giá sách.</summary>
    public const decimal ProcessingFee = 20000m;

    public static BusinessParameters Default { get; } = new();

    /// <summary>Tham số hợp lệ khi mọi giá trị dương (BR-35: "số dương").</summary>
    public bool IsValid => MaxBooks > 0 && LoanDays > 0 && FineRate > 0 && ReserveHours > 0;
}
