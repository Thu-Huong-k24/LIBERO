using System.Windows;
using System.Windows.Controls;
using LIBERO.Models;

namespace LIBERO.Controls;

/// <summary>
/// Thẻ sách (rộng 190): bìa, badge tồn kho, tên, tác giả, số bản sao. Là Button nên có Command/CommandParameter,
/// bàn phím và focus sẵn. Rê chuột: nổi lên 3px.
/// Dùng: &lt;controls:BookCard Book="{Binding}" Command="{Binding DataContext.OpenBookCommand, ...}" CommandParameter="{Binding}" /&gt;.
/// Giao diện: Resources/Styles/DataControls.xaml.
/// </summary>
public class BookCard : Button
{
    public static readonly DependencyProperty BookProperty = DependencyProperty.Register(
        nameof(Book), typeof(Book), typeof(BookCard), new PropertyMetadata(null));

    static BookCard()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(BookCard), new FrameworkPropertyMetadata(typeof(BookCard)));
    }

    public Book? Book
    {
        get => (Book?)GetValue(BookProperty);
        set => SetValue(BookProperty, value);
    }
}
