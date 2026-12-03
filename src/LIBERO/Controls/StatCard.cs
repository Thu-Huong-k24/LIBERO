using System.Windows;
using System.Windows.Controls;

namespace LIBERO.Controls;

/// <summary>Chiều xu hướng của KPI: hiện icon đường biểu đồ đi lên / đi xuống.</summary>
public enum TrendDirection
{
    None,
    Up,
    Down
}

/// <summary>
/// Thẻ thống kê. Hai dạng theo prototype:
/// - Có IconKind: ô icon 52px + số liệu lớn + nhãn (dashboard);
/// - Không có IconKind: nhãn, số liệu lớn, dòng xu hướng (thẻ KPI của báo cáo; dùng Trend + TrendDirection, ví dụ Trend="15,6% so với tháng 8" TrendDirection="Up").
/// Tone quyết định màu ô icon / màu số KPI. Giao diện: Resources/Styles/DataControls.xaml.
/// </summary>
public class StatCard : Control
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IconKindProperty = DependencyProperty.Register(
        nameof(IconKind), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(
        nameof(Tone), typeof(BadgeKind), typeof(StatCard), new PropertyMetadata(BadgeKind.Info));

    public static readonly DependencyProperty TrendProperty = DependencyProperty.Register(
        nameof(Trend), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty TrendDirectionProperty = DependencyProperty.Register(
        nameof(TrendDirection), typeof(TrendDirection), typeof(StatCard), new PropertyMetadata(TrendDirection.None));

    public static readonly DependencyProperty TrendToneProperty = DependencyProperty.Register(
        nameof(TrendTone), typeof(BadgeKind), typeof(StatCard), new PropertyMetadata(BadgeKind.Success));

    static StatCard()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(StatCard), new FrameworkPropertyMetadata(typeof(StatCard)));
    }

    public string Value
    {
        get => (string?)GetValue(ValueProperty) ?? string.Empty;
        set => SetValue(ValueProperty, value);
    }

    public string Label
    {
        get => (string?)GetValue(LabelProperty) ?? string.Empty;
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Khóa icon trong Resources/Icons.xaml (vd. "swap"); rỗng = dạng KPI không icon.</summary>
    public string IconKind
    {
        get => (string?)GetValue(IconKindProperty) ?? string.Empty;
        set => SetValue(IconKindProperty, value);
    }

    public BadgeKind Tone
    {
        get => (BadgeKind)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    /// <summary>Chiều xu hướng (icon đi lên / đi xuống). Hình dạng khác nhau nên không chỉ dựa vào màu.</summary>
    public TrendDirection TrendDirection
    {
        get => (TrendDirection)GetValue(TrendDirectionProperty);
        set => SetValue(TrendDirectionProperty, value);
    }

    /// <summary>Màu của dòng xu hướng: Success = tốt (mặc định), Danger = xấu. Tăng không luôn là tốt (vd. sách quá hạn).</summary>
    public BadgeKind TrendTone
    {
        get => (BadgeKind)GetValue(TrendToneProperty);
        set => SetValue(TrendToneProperty, value);
    }

    public string Trend
    {
        get => (string?)GetValue(TrendProperty) ?? string.Empty;
        set => SetValue(TrendProperty, value);
    }
}
