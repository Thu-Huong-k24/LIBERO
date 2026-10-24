using System.Windows;

namespace LIBERO.Helpers;

/// <summary>
/// Thời lượng animation theo cài đặt "giảm chuyển động" của Windows
/// (SystemParameters.ClientAreaAnimation = false thì animation tắt, đổi trạng thái ngay).
/// Dùng trong XAML: Duration="{x:Static helpers:MotionHelper.Normal}".
/// </summary>
public static class MotionHelper
{
    public static bool AnimationsEnabled => SystemParameters.ClientAreaAnimation;

    /// <summary>0,3 giây (công tắc, ngăn thông báo).</summary>
    public static Duration Normal =>
        AnimationsEnabled ? new Duration(TimeSpan.FromMilliseconds(300)) : new Duration(TimeSpan.Zero);

    /// <summary>0,2 giây (thu gọn/mở rộng sidebar).</summary>
    public static Duration Fast =>
        AnimationsEnabled ? new Duration(TimeSpan.FromMilliseconds(200)) : new Duration(TimeSpan.Zero);
}
