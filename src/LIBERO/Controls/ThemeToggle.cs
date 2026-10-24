using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using System.Windows.Media;
using LIBERO.Helpers;

namespace LIBERO.Controls;

/// <summary>
/// Công tắc sáng/tối dạng viên thuốc (không chữ): mặt trăng bên trái, mặt trời bên phải;
/// núm tròn nằm ở phía đang chọn (IsChecked = true là tối, núm ở phía mặt trăng).
/// Đổi trạng thái thì núm trượt trong 0,3 giây; nếu Windows bật "giảm chuyển động" thì đổi chỗ ngay.
/// Giao diện: Resources/Styles/ThemeToggle.xaml (cần phần tử PART_Knob).
/// </summary>
public class ThemeToggle : ToggleButton
{
    private const double Travel = 32;

    static ThemeToggle()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(ThemeToggle), new FrameworkPropertyMetadata(typeof(ThemeToggle)));
    }

    private FrameworkElement? _knob;
    private TranslateTransform? _shift;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        _knob = GetTemplateChild("PART_Knob") as FrameworkElement;
        if (_knob != null)
        {
            _shift = new TranslateTransform();
            _knob.RenderTransform = _shift;
            UpdateKnob(animate: false);
        }
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        UpdateKnob(animate: true);
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        UpdateKnob(animate: true);
    }

    private void UpdateKnob(bool animate)
    {
        if (_shift == null)
        {
            return;
        }

        var target = IsChecked == true ? 0.0 : Travel;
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
