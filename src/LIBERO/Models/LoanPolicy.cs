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

    /// <summary>
    /// BR-03 yêu cầu gia hạn chỉ khi "tài khoản không có sách quá hạn / nợ tiền phạt". Prototype chỉ chặn theo từng phiếu
    /// (phiếu quá hạn hoặc đã gia hạn). true = theo SRS (mặc định); false = hành vi như prototype.
    /// </summary>
    public const bool BlockRenewalWhenAccountHasOverdue = true;
}
