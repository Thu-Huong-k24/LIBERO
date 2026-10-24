using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LIBERO.Controls;

/// <summary>
/// Hiển thị icon vẽ bằng path (nét). Dùng: &lt;controls:Icon Kind="home" /&gt;.
/// Khóa Kind tương ứng "Icon.{Kind}" trong Resources/Icons.xaml.
/// Màu = Foreground; kích thước đặt bằng Width/Height (mặc định 20).
/// Giao diện của control nằm ở Resources/Styles/Icon.xaml.
/// </summary>
public class Icon : Control
{
    public static readonly DependencyProperty KindProperty =
        DependencyProperty.Register(
            nameof(Kind),
            typeof(string),
            typeof(Icon),
            new PropertyMetadata(string.Empty, OnKindChanged));

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(
            nameof(Data),
            typeof(Geometry),
            typeof(Icon),
            new PropertyMetadata(Geometry.Empty));

    public static readonly DependencyProperty StrokeWidthProperty =
        DependencyProperty.Register(
            nameof(StrokeWidth),
            typeof(double),
            typeof(Icon),
            new PropertyMetadata(1.8));

    static Icon()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(typeof(Icon)));
    }

    public Icon()
    {
        // Phòng trường hợp resource chưa sẵn sàng lúc Kind được gán trong XAML
        Loaded += (_, _) => ResolveGeometry();
    }

    public string Kind
    {
        get => (string)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public Geometry Data
    {
        get => (Geometry)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double StrokeWidth
    {
        get => (double)GetValue(StrokeWidthProperty);
        set => SetValue(StrokeWidthProperty, value);
    }

    private static void OnKindChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((Icon)d).ResolveGeometry();
    }

    private void ResolveGeometry()
    {
        if (string.IsNullOrEmpty(Kind))
        {
            Data = Geometry.Empty;
            return;
        }

        Data = TryFindResource("Icon." + Kind) as Geometry ?? Geometry.Empty;
    }
}
