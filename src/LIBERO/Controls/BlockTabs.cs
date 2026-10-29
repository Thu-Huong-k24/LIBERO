using System.Windows;
using System.Windows.Controls;

namespace LIBERO.Controls;

/// <summary>
/// Tab dạng khối chữ nhật bo góc (cao 40). Là ListBox: SelectedIndex / SelectedItem liên kết hai chiều được.
/// Dùng: &lt;controls:BlockTabs SelectedIndex="{Binding Tab}"&gt;&lt;ListBoxItem Content="Mượn" /&gt;...&lt;/controls:BlockTabs&gt;.
/// Khác UnderlineTabs (gạch chân, chỉ dùng ở màn xác thực). Giao diện: Resources/Styles/DataControls.xaml.
/// </summary>
public class BlockTabs : ListBox
{
    static BlockTabs()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(BlockTabs), new FrameworkPropertyMetadata(typeof(BlockTabs)));
    }
}
