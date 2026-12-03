namespace LIBERO.Models;

/// <summary>
/// Các quy tắc nghiệp vụ mượn trả lấy từ SRS (số hiệu BR trong ngoặc). Tập trung một chỗ để mock và giao diện dùng chung;
/// bản thật do máy chủ thực thi (Business Services).
/// </summary>
public static class LoanPolicy
{
    /// <summary>BR-01: mượn tối đa 5 cuốn cùng lúc.</summary>
    public static int MaxActiveLoans { get; private set; } = 5;

    /// <summary>BR-02: thời gian mượn 14 ngày.</summary>
    public static int LoanDays { get; private set; } = 14;

    /// <summary>BR-03: mỗi lượt mượn gia hạn tối đa 1 lần.</summary>
    public static int MaxRenewals { get; private set; } = 1;

    /// <summary>BR-03: mỗi lần gia hạn thêm 7 ngày.</summary>
    public static int RenewDays { get; private set; } = 7;

    /// <summary>BR-04: giữ sách tối đa 72 giờ tại quầy.</summary>
    public static int ReservationHoldHours { get; private set; } = 72;

    /// <summary>BR-05: phạt 5.000 VND mỗi cuốn mỗi ngày quá hạn.</summary>
    public static decimal FinePerDay { get; private set; } = 5000;

    /// <summary>BR-11: nhắc lịch trả sách trước 2 ngày, nhắc đơn đặt giữ sắp hết hạn trước 12 giờ.</summary>
    public const int DueSoonDays = 2;

    public const int ReservationExpiringHours = 12;

    /// <summary>BR-06: phí xử lý khi làm mất/hỏng sách (VND), cộng với 100% giá sách.</summary>
    public static decimal ProcessingFee { get; private set; } = 20000;

    /// <summary>BR-35: áp cấu hình mới cho các giao dịch tạo sau đó (không sửa lại phiếu đã tạo: phiếu giữ bản chụp mức phạt).</summary>
    public static void Apply(SystemSettings settings)
    {
        MaxActiveLoans = settings.MaxActiveLoans;
        LoanDays = settings.LoanDays;
        RenewDays = settings.RenewDays;
        MaxRenewals = settings.MaxRenewals;
        ReservationHoldHours = settings.ReservationHoldHours;
        FinePerDay = settings.FinePerDay;
        ProcessingFee = settings.ProcessingFee;
    }

    public static void ResetDefaults() => Apply(new SystemSettings());

    /// <summary>Số ngày trả trễ so với hạn (0 nếu đúng hạn).</summary>
    public static int DaysLate(DateTime dueDate, DateTime returnDate) => Math.Max(0, (returnDate.Date - dueDate.Date).Days);

    /// <summary>BR-05: phạt quá hạn = số ngày trễ x 5.000 VND.</summary>
    public static decimal LateFine(DateTime dueDate, DateTime returnDate) => LateFine(dueDate, returnDate, FinePerDay);

    public static decimal LateFine(DateTime dueDate, DateTime returnDate, decimal finePerDay) => DaysLate(dueDate, returnDate) * finePerDay;

    /// <summary>BR-06: đền bù hỏng/mất = 100% giá sách + 20.000 VND.</summary>
    public static decimal Compensation(decimal bookPrice) => Compensation(bookPrice, ProcessingFee);

    public static decimal Compensation(decimal bookPrice, decimal processingFee) => bookPrice + processingFee;

    /// <summary>
    /// BR-03 yêu cầu gia hạn chỉ khi "tài khoản không có sách quá hạn / nợ tiền phạt". Prototype chỉ chặn theo từng phiếu
    /// (phiếu quá hạn hoặc đã gia hạn). true = theo SRS (mặc định); false = hành vi như prototype.
    /// </summary>
    public const bool BlockRenewalWhenAccountHasOverdue = true;
}
