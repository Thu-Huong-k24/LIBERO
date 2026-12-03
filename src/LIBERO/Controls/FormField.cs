using System.Windows;
using System.Windows.Controls;

namespace LIBERO.Controls;

/// <summary>
/// Khung cho một ô nhập: nhãn phía trên, ô nhập (Content), thông báo lỗi màu đỏ phía dưới (ẩn khi không có lỗi).
/// Dùng: &lt;controls:FormField Label="Email" ErrorText="{Binding EmailError}"&gt;&lt;TextBox .../&gt;&lt;/controls:FormField&gt;
/// Giao diện: Resources/Styles/FormControls.xaml.
/// </summary>
public class FormField : ContentControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(FormField), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorTextProperty =
        DependencyProperty.Register(nameof(ErrorText), typeof(string), typeof(FormField), new PropertyMetadata(string.Empty, OnErrorTextChanged));

    private static readonly DependencyPropertyKey HasErrorPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(HasError), typeof(bool), typeof(FormField), new PropertyMetadata(false));

    public static readonly DependencyProperty HasErrorProperty = HasErrorPropertyKey.DependencyProperty;

    static FormField()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(FormField), new FrameworkPropertyMetadata(typeof(FormField)));
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string ErrorText
    {
        get => (string)GetValue(ErrorTextProperty);
        set => SetValue(ErrorTextProperty, value);
    }

    public bool HasError => (bool)GetValue(HasErrorProperty);

    private static void OnErrorTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        d.SetValue(HasErrorPropertyKey, !string.IsNullOrEmpty(e.NewValue as string));
    }
}
