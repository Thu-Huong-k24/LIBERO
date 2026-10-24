using System.Windows;
using System.Windows.Threading;
using LIBERO.ViewModels.Shell;

namespace LIBERO;

/// <summary>
/// Cửa sổ khung ứng dụng. Code-behind chỉ lo việc thuần giao diện:
/// báo vị trí cuộn cho dịch vụ điều hướng và khôi phục vị trí cuộn khi quay lại trang trước.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ShellViewModel oldShell)
        {
            oldShell.ScrollRequested -= OnScrollRequested;
        }

        if (e.NewValue is ShellViewModel shell)
        {
            shell.AttachScrollProvider(() => PageScroll.VerticalOffset);
            shell.ScrollRequested += OnScrollRequested;
        }
    }

    private void OnScrollRequested(double offset)
    {
        // Đợi bố cục của trang mới xong rồi mới cuộn
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => PageScroll.ScrollToVerticalOffset(offset)));
    }
}
