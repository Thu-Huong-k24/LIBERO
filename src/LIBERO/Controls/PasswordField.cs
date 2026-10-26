using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace LIBERO.Controls;

/// <summary>
/// Ô mật khẩu có nút mắt hiện/ẩn. Password liên kết hai chiều với ViewModel (PasswordBox gốc không binding được).
/// Mặc định ẩn (mắt gạch chéo); bấm mắt thì hiện văn bản và đổi sang mắt mở; nội dung đang gõ không bị mất.
/// Giao diện: Resources/Styles/FormControls.xaml (cần PART_PasswordBox, PART_TextBox).
/// </summary>
public class PasswordField : Control
{
    public static readonly DependencyProperty PasswordProperty =
        DependencyProperty.Register(
            nameof(Password),
            typeof(string),
            typeof(PasswordField),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPasswordChanged));

    public static readonly DependencyProperty IsPasswordVisibleProperty =
        DependencyProperty.Register(
            nameof(IsPasswordVisible),
            typeof(bool),
            typeof(PasswordField),
            new PropertyMetadata(false, OnIsPasswordVisibleChanged));

    private PasswordBox? _passwordBox;
    private TextBox? _textBox;
    private bool _isSyncing;

    static PasswordField()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(PasswordField), new FrameworkPropertyMetadata(typeof(PasswordField)));
    }

    public string Password
    {
        get => (string?)GetValue(PasswordProperty) ?? string.Empty;
        set => SetValue(PasswordProperty, value ?? string.Empty);
    }

    public bool IsPasswordVisible
    {
        get => (bool)GetValue(IsPasswordVisibleProperty);
        set => SetValue(IsPasswordVisibleProperty, value);
    }

    public override void OnApplyTemplate()
    {
        DetachInnerControls();
        base.OnApplyTemplate();

        _passwordBox = GetTemplateChild("PART_PasswordBox") as PasswordBox;
        _textBox = GetTemplateChild("PART_TextBox") as TextBox;

        if (_passwordBox != null)
        {
            _passwordBox.PasswordChanged += OnPasswordBoxChanged;
        }

        if (_textBox != null)
        {
            _textBox.TextChanged += OnTextBoxChanged;
        }

        PushPasswordToInnerControls();
    }

    private void DetachInnerControls()
    {
        if (_passwordBox != null)
        {
            _passwordBox.PasswordChanged -= OnPasswordBoxChanged;
        }

        if (_textBox != null)
        {
            _textBox.TextChanged -= OnTextBoxChanged;
        }
    }

    private void OnPasswordBoxChanged(object sender, RoutedEventArgs e)
    {
        if (_isSyncing || _passwordBox == null)
        {
            return;
        }

        SetCurrentValue(PasswordProperty, _passwordBox.Password);
    }

    private void OnTextBoxChanged(object sender, TextChangedEventArgs e)
    {
        if (_isSyncing || _textBox == null)
        {
            return;
        }

        SetCurrentValue(PasswordProperty, _textBox.Text);
    }

    private static void OnPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((PasswordField)d).PushPasswordToInnerControls();
    }

    private void PushPasswordToInnerControls()
    {
        var value = Password;
        _isSyncing = true;
        try
        {
            if (_passwordBox != null && _passwordBox.Password != value)
            {
                _passwordBox.Password = value;
            }

            if (_textBox != null && _textBox.Text != value)
            {
                _textBox.Text = value;
            }
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private static void OnIsPasswordVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (PasswordField)d;
        if (!field.IsKeyboardFocusWithin)
        {
            return;
        }

        // Giống prototype: chuyển con trỏ vào ô đang hiển thị để người dùng gõ tiếp
        field.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (field.IsPasswordVisible)
            {
                if (field._textBox != null)
                {
                    field._textBox.Focus();
                    field._textBox.CaretIndex = field._textBox.Text.Length;
                }
            }
            else
            {
                field._passwordBox?.Focus();
            }
        }));
    }
}
