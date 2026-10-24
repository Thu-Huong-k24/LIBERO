using System.Windows;

namespace LIBERO.Helpers;

/// <summary>
/// Thuộc tính đính kèm cho ô nhập liệu. <see cref="HintProperty"/> là chữ gợi ý (placeholder)
/// hiện khi ô trống; được template trong Resources/Styles/Inputs.xaml đọc.
/// </summary>
public static class InputAssist
{
    public static readonly DependencyProperty HintProperty =
        DependencyProperty.RegisterAttached(
            "Hint",
            typeof(string),
            typeof(InputAssist),
            new PropertyMetadata(string.Empty));

    public static string GetHint(DependencyObject element) => (string)element.GetValue(HintProperty);

    public static void SetHint(DependencyObject element, string value) => element.SetValue(HintProperty, value);
}
