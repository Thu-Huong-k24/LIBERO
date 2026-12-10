namespace LIBERO.Api.Domain;

/// <summary>
/// Quy tắc "ngày" duy nhất của hệ thống (D-05, D-19): ngày lịch theo múi giờ Asia/Ho_Chi_Minh; thời điểm lưu UTC.
/// Việt Nam không dùng giờ mùa hè (không đổi giờ từ 1975), nên dùng độ lệch cố định UTC+7. Cách này không phụ thuộc
/// cơ sở dữ liệu múi giờ của hệ điều hành (Windows và Linux CI cho cùng kết quả); test đối chiếu với TimeZoneInfo.
/// </summary>
public static class VietnamCalendar
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    /// <summary>Ngày lịch (giờ Việt Nam) của một thời điểm tuyệt đối.</summary>
    public static DateOnly ToLocalDate(DateTimeOffset instant)
        => DateOnly.FromDateTime(instant.UtcDateTime.Add(Offset));

    /// <summary>Thời điểm UTC của 00:00 giờ Việt Nam ngày <paramref name="date"/>.</summary>
    public static DateTimeOffset StartOfDayUtc(DateOnly date)
        => new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();

    /// <summary>Số ngày lịch từ <paramref name="from"/> đến <paramref name="to"/> (âm nếu <paramref name="to"/> sớm hơn).</summary>
    public static int DaysBetween(DateTimeOffset from, DateTimeOffset to)
        => ToLocalDate(to).DayNumber - ToLocalDate(from).DayNumber;
}
