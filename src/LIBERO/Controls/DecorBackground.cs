using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using LIBERO.Helpers;

namespace LIBERO.Controls;

/// <summary>
/// Nền động theo prototype (".dc"): họa tiết nổi nhẹ nhàng (táo ở chế độ sáng; sách và chồng sách ở chế độ tối) và một kính lúp
/// bay chéo màn hình. Dữ liệu bố cục ở <see cref="DecorLayout"/>. Đặt dưới cùng của cửa sổ, không nhận chuột/bàn phím.
///
/// Vòng đời (một instance duy nhất, đặt trong MainWindow):
///  - Chỉ đăng ký CompositionTarget.Rendering khi đang hiển thị, cửa sổ không thu nhỏ và Windows cho phép hiệu ứng
///    (SystemParameters.ClientAreaAnimation); ngược lại hủy đăng ký và vẽ trạng thái tĩnh (như prefers-reduced-motion).
///  - Vẽ tối đa ~30 khung/giây bằng một lần OnRender (không Storyboard, không tạo thêm đối tượng animation khi đổi màn hình/theme).
///  - Unloaded gỡ mọi đăng ký sự kiện (tránh rò bộ nhớ). Đổi theme chỉ đổi <see cref="IsDark"/> rồi vẽ lại.
/// </summary>
public sealed class DecorBackground : FrameworkElement
{
    public static readonly DependencyProperty IsDarkProperty =
        DependencyProperty.Register(
            nameof(IsDark),
            typeof(bool),
            typeof(DecorBackground),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double MinFrameSeconds = 1.0 / 30.0;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Window? _window;
    private bool _subscribedRendering;
    private TimeSpan _lastRenderTime = TimeSpan.MinValue;

    private ImageSource? _apple;
    private ImageSource? _book;
    private ImageSource? _stack;
    private ImageSource? _magnifier;
    private ImageSource? _bookDark;
    private ImageSource? _stackDark;
    private ImageSource? _magnifierDark;

    public DecorBackground()
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
        SnapsToDevicePixels = false;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += (_, _) => UpdateRunning();
    }

    /// <summary>true: chế độ tối (sách và chồng sách sáng màu thay cho táo).</summary>
    public bool IsDark
    {
        get => (bool)GetValue(IsDarkProperty);
        set => SetValue(IsDarkProperty, value);
    }

    /// <summary>Đang chạy chuyển động (đã đăng ký Rendering).</summary>
    public bool IsAnimating => _subscribedRendering;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window != null)
        {
            _window.StateChanged += OnWindowStateChanged;
        }

        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        UpdateRunning();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_window != null)
        {
            _window.StateChanged -= OnWindowStateChanged;
            _window = null;
        }

        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        SetRendering(false);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateRunning();

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
        {
            UpdateRunning();
        }
    }

    private void UpdateRunning()
    {
        var shouldRun = IsLoaded
                        && IsVisible
                        && MotionHelper.AnimationsEnabled
                        && _window?.WindowState != WindowState.Minimized;
        SetRendering(shouldRun);
        InvalidateVisual();
    }

    private void SetRendering(bool run)
    {
        if (run == _subscribedRendering)
        {
            return;
        }

        if (run)
        {
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        _subscribedRendering = run;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = e is RenderingEventArgs args ? args.RenderingTime : _clock.Elapsed;
        if (_lastRenderTime != TimeSpan.MinValue && (now - _lastRenderTime).TotalSeconds < MinFrameSeconds)
        {
            return;
        }

        _lastRenderTime = now;
        InvalidateVisual();
    }

    private void EnsureImages()
    {
        if (_apple != null)
        {
            return;
        }

        _apple = Find("Img.DecorApple");
        _book = Find("Img.DecorBook");
        _stack = Find("Img.DecorBooks");
        _magnifier = Find("Img.DecorMagnifier");
        _bookDark = Find("Img.DecorBookDark");
        _stackDark = Find("Img.DecorBooksDark");
        _magnifierDark = Find("Img.DecorMagnifierDark");
    }

    private static ImageSource? Find(string key) => Application.Current?.TryFindResource(key) as ImageSource;

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        EnsureImages();
        var dark = IsDark;
        var animate = _subscribedRendering;
        var seconds = animate ? _clock.Elapsed.TotalSeconds : 0;

        foreach (var item in DecorLayout.Items)
        {
            // Chế độ sáng: chỉ táo. Chế độ tối: chỉ sách và chồng sách (prototype ẩn nhóm còn lại).
            var image = item.Kind switch
            {
                DecorKind.Apple => dark ? null : _apple,
                DecorKind.Book => dark ? _bookDark : null,
                DecorKind.Stack => dark ? _stackDark : null,
                _ => null
            };
            if (image == null)
            {
                continue;
            }

            var progress = animate ? DecorLayout.FloatProgress(seconds, item.PeriodSeconds, item.DelaySeconds) : 0;
            var matrix = Matrix.Identity;
            matrix.RotateAt(item.RotationDeg + item.DrDeg * progress, item.Width / 2, item.Height / 2);
            matrix.Translate(item.LeftPercent / 100 * width + item.Dx * progress, item.TopPercent / 100 * height + item.Dy * progress);
            Draw(drawingContext, image, matrix, item.Width, item.Height, item.Opacity);
        }

        var wanderer = dark ? _magnifierDark : _magnifier;
        if (wanderer != null)
        {
            var (x, y, angle) = animate
                ? DecorLayout.WandererAt(seconds / DecorLayout.WandererPeriodSeconds)
                : DecorLayout.WandererStatic;
            var matrix = Matrix.Identity;
            matrix.RotateAt(angle, DecorLayout.WandererWidth / 2, DecorLayout.WandererHeight / 2);
            matrix.Translate(x / 100 * width, y / 100 * height);
            Draw(drawingContext, wanderer, matrix, DecorLayout.WandererWidth, DecorLayout.WandererHeight, DecorLayout.WandererOpacity);
        }
    }

    private static void Draw(DrawingContext dc, ImageSource image, Matrix matrix, double width, double height, double opacity)
    {
        dc.PushTransform(new MatrixTransform(matrix));
        dc.PushOpacity(opacity);
        dc.DrawImage(image, new Rect(0, 0, width, height));
        dc.Pop();
        dc.Pop();
    }
}
