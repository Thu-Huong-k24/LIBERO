using System.Globalization;
using LIBERO.Models;

namespace LIBERO.ViewModels.Reader;

/// <summary>Định dạng hiển thị dùng chung cho các màn hình Độc giả (tiếng Việt).</summary>
public static class ReaderText
{
    private static readonly CultureInfo Vietnamese = new("vi-VN");

    public static string Date(DateTime value) => value.ToString("dd/MM/yyyy", Vietnamese);

    public static string DateTimeText(DateTime value) => value.ToString("dd/MM/yyyy HH:mm", Vietnamese);

    public static string Money(decimal value) => string.Format(Vietnamese, "{0:N0} ₫", value);

    public static string Stars(double rating)
    {
        var filled = Math.Clamp((int)Math.Round(rating), 0, 5);
        return new string('★', filled) + new string('☆', 5 - filled);
    }

    public static string StockLabel(StockStatus status) => status switch
    {
        StockStatus.Available => "Sẵn sàng",
        StockStatus.Limited => "Còn ít",
        _ => "Hết sách"
    };

    /// <summary>Thời gian còn lại đến hạn giữ sách: "55 giờ", "40 phút" hoặc "Đã hết hạn".</summary>
    public static string Remaining(TimeSpan span)
    {
        if (span <= TimeSpan.Zero)
        {
            return "Đã hết hạn";
        }

        return span.TotalHours >= 1
            ? $"{(int)Math.Floor(span.TotalHours)} giờ"
            : $"{Math.Max(1, (int)Math.Floor(span.TotalMinutes))} phút";
    }
}
