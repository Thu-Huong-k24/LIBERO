using System.Windows;
using System.Windows.Controls;

namespace LIBERO.Controls;

/// <summary>
/// Thẻ thống kê. Hai dạng theo prototype:
/// - Có IconKind: ô icon 52px + số liệu lớn + nhãn (dashboard);
/// - Không có IconKind: nhãn, số liệu lớn, dòng xu hướng (thẻ KPI của báo cáo; dùng Trend, ví dụ "▲ 15,6% so với tháng 8").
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

    public string Trend
    {
        get => (string?)GetValue(TrendProperty) ?? string.Empty;
        set => SetValue(TrendProperty, value);
    }
}
