namespace LIBERO.Models;

/// <summary>
/// Các quy tắc nghiệp vụ mượn trả lấy từ SRS (số hiệu BR trong ngoặc). Tập trung một chỗ để mock và giao diện dùng chung;
/// bản thật do máy chủ thực thi (Business Services).
/// </summary>
public static class LoanPolicy
{
    /// <summary>BR-01: mượn tối đa 5 cuốn cùng lúc.</summary>
    public const int MaxActiveLoans = 5;

    /// <summary>BR-02: thời gian mượn 14 ngày.</summary>
    public const int LoanDays = 14;

    /// <summary>BR-03: mỗi lượt mượn gia hạn tối đa 1 lần.</summary>
    public const int MaxRenewals = 1;

    /// <summary>BR-03: mỗi lần gia hạn thêm 7 ngày.</summary>
    public const int RenewDays = 7;

    /// <summary>BR-04: giữ sách tối đa 72 giờ tại quầy.</summary>
    public const int ReservationHoldHours = 72;

    /// <summary>BR-05: phạt 5.000 VND mỗi cuốn mỗi ngày quá hạn.</summary>
    public const decimal FinePerDay = 5000;

    /// <summary>BR-11: nhắc lịch trả sách trước 2 ngày, nhắc đơn đặt giữ sắp hết hạn trước 12 giờ.</summary>
    public const int DueSoonDays = 2;

    public const int ReservationExpiringHours = 12;

    /// <summary>BR-06: phí xử lý khi làm mất/hỏng sách (VND), cộng với 100% giá sách.</summary>
    public const decimal ProcessingFee = 20000;

    /// <summary>Số ngày trả trễ so với hạn (0 nếu đúng hạn).</summary>
    public static int DaysLate(DateTime dueDate, DateTime returnDate) => Math.Max(0, (returnDate.Date - dueDate.Date).Days);

    /// <summary>BR-05: phạt quá hạn = số ngày trễ x 5.000 VND.</summary>
    public static decimal LateFine(DateTime dueDate, DateTime returnDate) => DaysLate(dueDate, returnDate) * FinePerDay;

    /// <summary>BR-06: đền bù hỏng/mất = 100% giá sách + 20.000 VND.</summary>
    public static decimal Compensation(decimal bookPrice) => bookPrice + ProcessingFee;

    /// <summary>
    /// BR-03 yêu cầu gia hạn chỉ khi "tài khoản không có sách quá hạn / nợ tiền phạt". Prototype chỉ chặn theo từng phiếu
    /// (phiếu quá hạn hoặc đã gia hạn). true = theo SRS (mặc định); false = hành vi như prototype.
    /// </summary>
    public const bool BlockRenewalWhenAccountHasOverdue = true;
}
