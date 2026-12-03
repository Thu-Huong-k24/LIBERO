using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LIBERO.Controls;

/// <summary>
/// Biểu đồ cột (và đường tùy chọn) vẽ tay bằng WPF, không cần thư viện biểu đồ: cột = BarValues, đường = LineValues,
/// nhãn trục X = Labels. Màu lấy từ các thuộc tính Brush (gán bằng DynamicResource để đổi theo giao diện sáng/tối).
/// Dùng cho "Xu hướng mượn trả" (cột + đường) và "Doanh thu phạt" (chỉ cột) ở Báo cáo và Tổng quan quản trị.
/// </summary>
public class TrendChart : FrameworkElement
{
    public static readonly DependencyProperty LabelsProperty = Reg<IList>(nameof(Labels));
    public static readonly DependencyProperty BarValuesProperty = Reg<IList>(nameof(BarValues));
    public static readonly DependencyProperty LineValuesProperty = Reg<IList>(nameof(LineValues));
    public static readonly DependencyProperty BarBrushProperty = Reg<Brush>(nameof(BarBrush));
    public static readonly DependencyProperty LineBrushProperty = Reg<Brush>(nameof(LineBrush));
    public static readonly DependencyProperty GridBrushProperty = Reg<Brush>(nameof(GridBrush));
    public static readonly DependencyProperty LabelBrushProperty = Reg<Brush>(nameof(LabelBrush));
    public static readonly DependencyProperty ValueFormatProperty = Reg<string>(nameof(ValueFormat), "N0");

    private static DependencyProperty Reg<T>(string name, T? defaultValue = default)
        => DependencyProperty.Register(name, typeof(T), typeof(TrendChart), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public IList? Labels { get => (IList?)GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }

    public IList? BarValues { get => (IList?)GetValue(BarValuesProperty); set => SetValue(BarValuesProperty, value); }

    public IList? LineValues { get => (IList?)GetValue(LineValuesProperty); set => SetValue(LineValuesProperty, value); }

    public Brush? BarBrush { get => (Brush?)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }

    public Brush? LineBrush { get => (Brush?)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    public Brush? GridBrush { get => (Brush?)GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }

    public Brush? LabelBrush { get => (Brush?)GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }

    /// <summary>Định dạng số cho nhãn giá trị (mặc định N0).</summary>
    public string ValueFormat { get => (string)GetValue(ValueFormatProperty); set => SetValue(ValueFormatProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
        => new(double.IsInfinity(availableSize.Width) ? 320 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 200 : availableSize.Height);

    private static double[] ToDoubles(IList? list)
        => list == null ? Array.Empty<double>() : list.Cast<object>().Select(o => Convert.ToDouble(o, CultureInfo.InvariantCulture)).ToArray();

    /// <summary>Làm tròn lên mốc "đẹp" (1, 2, 5 x 10^k) cho trục Y.</summary>
    internal static double NiceMax(double max)
    {
        if (max <= 0)
        {
            return 1;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(max)));
        foreach (var step in new[] { 1d, 2d, 5d, 10d })
        {
            if (max <= step * magnitude)
            {
                return step * magnitude;
            }
        }

        return 10 * magnitude;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bars = ToDoubles(BarValues);
        var line = ToDoubles(LineValues);
        var labels = Labels?.Cast<object>().Select(o => o?.ToString() ?? string.Empty).ToArray() ?? Array.Empty<string>();
        var n = Math.Max(bars.Length, Math.Max(line.Length, labels.Length));
        var width = ActualWidth;
        var height = ActualHeight;
        if (n == 0 || width < 80 || height < 60)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var gridPen = new Pen(GridBrush ?? Brushes.LightGray, 1);
        var labelBrush = LabelBrush ?? Brushes.Gray;
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        FormattedText Text(string s, double size, Brush brush)
            => new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush, dpi);

        var max = NiceMax(Math.Max(bars.DefaultIfEmpty(0).Max(), line.DefaultIfEmpty(0).Max()));
        var left = 46d;
        var top = 14d;
        var bottom = 24d;
        var plotW = width - left - 8;
        var plotH = height - top - bottom;
        var slot = plotW / n;

        // Lưới ngang + nhãn trục Y (5 mốc)
        for (var i = 0; i <= 4; i++)
        {
            var y = top + plotH * (1 - i / 4d);
            dc.DrawLine(gridPen, new Point(left, y), new Point(left + plotW, y));
            var t = Text((max * i / 4d).ToString(ValueFormat, CultureInfo.CurrentUICulture), 11, labelBrush);
            dc.DrawText(t, new Point(left - 6 - t.Width, y - t.Height / 2));
        }

        double YOf(double v) => top + plotH * (1 - Math.Min(v, max) / max);

        // Cột
        var barW = Math.Min(40, slot * 0.5);
        for (var i = 0; i < bars.Length; i++)
        {
            var x = left + slot * i + (slot - barW) / 2;
            var y = YOf(bars[i]);
            var h = Math.Max(0, top + plotH - y);
            if (h > 0)
            {
                dc.DrawRoundedRectangle(BarBrush ?? Brushes.SaddleBrown, null, new Rect(x, y, barW, h), 4, 4);
            }
        }

        // Đường + điểm
        if (line.Length > 0)
        {
            var linePen = new Pen(LineBrush ?? Brushes.Goldenrod, 2.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var points = line.Select((v, i) => new Point(left + slot * i + slot / 2, YOf(v))).ToArray();
            if (points.Length > 1)
            {
                var geometry = new StreamGeometry();
                using (var ctx = geometry.Open())
                {
                    ctx.BeginFigure(points[0], false, false);
                    ctx.PolyLineTo(points.Skip(1).ToArray(), true, true);
                }

                geometry.Freeze();
                dc.DrawGeometry(null, linePen, geometry);
            }

            foreach (var p in points)
            {
                dc.DrawEllipse(Brushes.White, linePen, p, 3.5, 3.5);
            }
        }

        // Nhãn trục X
        for (var i = 0; i < labels.Length; i++)
        {
            var t = Text(labels[i], 11, labelBrush);
            dc.DrawText(t, new Point(left + slot * i + (slot - t.Width) / 2, top + plotH + 6));
        }
    }
}
