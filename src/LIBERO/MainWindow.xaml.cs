using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Threading;
using LIBERO.Helpers;
using LIBERO.ViewModels.Shell;

namespace LIBERO;

/// <summary>
/// Cửa sổ khung ứng dụng. Code-behind chỉ lo việc thuần giao diện:
/// báo vị trí cuộn cho dịch vụ điều hướng, khôi phục vị trí cuộn khi quay lại trang trước,
/// và nối các nút Thu nhỏ / Phóng to / Khôi phục / Đóng của thanh tiêu đề tự vẽ với cửa sổ.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;

        // Lệnh cửa sổ cho TitleBarView (SystemCommands giữ đúng hành vi Windows: animation, Snap, khôi phục kích thước)
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand, (_, _) => SystemCommands.RestoreWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));

        MaximizedWindowBounds.Attach(this);
        StateChanged += OnStateChanged;
    }

    /// <summary>Phóng to: bỏ vùng đổi cỡ ở mép để nút Đóng sát mép trên-phải bấm được; về Normal: trả lại 6 px.</summary>
    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowChrome.GetWindowChrome(this) is { } chrome)
        {
            chrome.ResizeBorderThickness = WindowState == WindowState.Maximized ? new Thickness(0) : new Thickness(6);
        }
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
