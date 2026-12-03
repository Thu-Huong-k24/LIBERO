using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LIBERO.Converters;

/// <summary>
/// Hiện phần tử khi bề rộng thực tế (ActualWidth của một phần tử khác) đủ lớn, ngược lại ẩn hẳn (Collapsed) để cột Auto thu về 0.
/// Dùng cho "co giãn theo không gian thật" (mascot ở hero) thay vì gắn với một kích thước cửa sổ cố định.
/// ConverterParameter = ngưỡng (DIP). Ngưỡng vào/ra bằng nhau là đủ: việc ẩn mascot không đổi ActualWidth của khung chứa nên không dao động.
/// </summary>
public sealed class MinWidthToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var threshold = parameter is null ? 0d : System.Convert.ToDouble(parameter, CultureInfo.InvariantCulture);
        return value is double width && width >= threshold ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
