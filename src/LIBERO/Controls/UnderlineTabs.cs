using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LIBERO.Helpers;

namespace LIBERO.Controls;

/// <summary>
/// Tab gạch chân có thanh vàng trượt (dùng ở màn Đăng nhập / Đăng ký). Là ListBox: SelectedIndex liên kết
/// hai chiều được. Chọn tab khác thì thanh trượt trong 0,3 giây; nếu Windows bật "giảm chuyển động" thì đổi chỗ ngay.
/// Giao diện: Resources/Styles/FormControls.xaml (cần phần tử PART_Indicator).
/// </summary>
public class UnderlineTabs : ListBox
{
    private Border? _indicator;
    private TranslateTransform? _shift;

    static UnderlineTabs()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UnderlineTabs), new FrameworkPropertyMetadata(typeof(UnderlineTabs)));
    }

    public UnderlineTabs()
    {
        SelectionChanged += (_, _) => UpdateIndicator(animate: true);
        SizeChanged += (_, _) => UpdateIndicator(animate: false);
        Loaded += (_, _) => UpdateIndicator(animate: false);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        _indicator = GetTemplateChild("PART_Indicator") as Border;
        if (_indicator != null)
        {
            _shift = new TranslateTransform();
            _indicator.RenderTransform = _shift;
            UpdateIndicator(animate: false);
        }
    }

    private void UpdateIndicator(bool animate)
    {
        if (_indicator == null || _shift == null || Items.Count == 0 || ActualWidth <= 0)
        {
            return;
        }

        var tabWidth = ActualWidth / Items.Count;
        _indicator.Width = tabWidth;

        var target = Math.Max(0, SelectedIndex) * tabWidth;
        var from = _shift.X;

        _shift.BeginAnimation(TranslateTransform.XProperty, null);
        _shift.X = from;

        if (!animate || !MotionHelper.AnimationsEnabled || Math.Abs(from - target) < 0.01)
        {
            _shift.X = target;
            return;
        }

        var animation = new DoubleAnimation(from, target, MotionHelper.Normal)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        animation.Completed += (_, _) =>
        {
            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.X = target;
        };
        _shift.BeginAnimation(TranslateTransform.XProperty, animation);
    }
}
