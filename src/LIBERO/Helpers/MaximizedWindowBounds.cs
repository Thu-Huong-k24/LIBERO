using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LIBERO.Helpers;

/// <summary>
/// Cửa sổ WindowStyle="None" + WindowChrome khi phóng to thường tràn ra ngoài màn hình vài pixel và/hoặc che thanh Taskbar.
/// Lớp này chặn WM_GETMINMAXINFO để giới hạn kích thước phóng to bằng vùng làm việc (work area) của màn hình hiện tại
/// (đã trừ Taskbar). Số liệu lấy theo pixel vật lý từ Windows nên đúng với mọi mức DPI và nhiều màn hình.
/// Chỉ ghi MaxSize / MaxPosition / MaxTrackSize; không chạm MinTrackSize nên MinWidth/MinHeight của cửa sổ vẫn có hiệu lực.
/// </summary>
public static class MaximizedWindowBounds
{
    private const int WmGetMinMaxInfo = 0x0024;
    private const int MonitorDefaultToNearest = 2;

    public static void Attach(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            if (PresentationSource.FromVisual(window) is HwndSource source)
            {
                source.AddHook(WindowProc);
            }
        };
    }

    private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo)
        {
            ApplyWorkArea(hwnd, lParam);
        }

        return IntPtr.Zero;
    }

    private static void ApplyWorkArea(IntPtr hwnd, IntPtr lParam)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return;
        }

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var minMax = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        minMax.MaxPosition.X = Math.Abs(info.Work.Left - info.Monitor.Left);
        minMax.MaxPosition.Y = Math.Abs(info.Work.Top - info.Monitor.Top);
        minMax.MaxSize.X = Math.Abs(info.Work.Right - info.Work.Left);
        minMax.MaxSize.Y = Math.Abs(info.Work.Bottom - info.Work.Top);

        // Windows giới hạn cả cỡ phóng to bằng MaxTrackSize; đảm bảo nó không nhỏ hơn work area (màn hình phụ lớn hơn màn chính).
        // Không đụng MinTrackSize: WPF đã đặt nó từ MinWidth/MinHeight của cửa sổ.
        minMax.MaxTrackSize.X = Math.Max(minMax.MaxTrackSize.X, minMax.MaxSize.X);
        minMax.MaxTrackSize.Y = Math.Max(minMax.MaxTrackSize.Y, minMax.MaxSize.Y);
        Marshal.StructureToPtr(minMax, lParam, true);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint Reserved;
        public NativePoint MaxSize;
        public NativePoint MaxPosition;
        public NativePoint MinTrackSize;
        public NativePoint MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public int Flags;
    }
}
