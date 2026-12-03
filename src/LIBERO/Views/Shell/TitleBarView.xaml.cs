using System.Windows.Controls;

namespace LIBERO.Views.Shell;

/// <summary>Thanh tiêu đề tự vẽ của MainWindow. Không có logic: lệnh cửa sổ do MainWindow xử lý (SystemCommands).</summary>
public partial class TitleBarView : UserControl
{
    public TitleBarView()
    {
        InitializeComponent();
    }
}
