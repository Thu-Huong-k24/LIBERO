using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LIBERO.Models;

namespace LIBERO.Controls;

/// <summary>
/// Bìa sách vẽ bằng code: 8 kiểu thiết kế sẵn (BookCoverStyle) + kiểu dự phòng, hoặc ảnh bìa tải lên (CoverImagePath).
/// Thiết kế gốc 300x420, co giãn kiểu "lấp đầy" (UniformToFill) theo kích thước control (Width/Height), nên dùng được từ
/// ảnh thu nhỏ trong bảng đến bìa lớn ở trang chi tiết. Màu bìa cố định (không đổi theo theme sáng/tối).
/// Dùng: &lt;controls:BookCover Width="190" Height="260" CoverStyle="Algorithms" Title="..." Author="..." /&gt;
/// </summary>
public sealed class BookCover : FrameworkElement
{
    private const double DesignWidth = 300;
    private const double DesignHeight = 420;

    private readonly record struct Palette(Color Background, Color Accent, Color Light);

    private static readonly Palette[] Palettes =
    {
        new(Rgb(0x4A3428), Rgb(0xC49A5A), Rgb(0xF6EBD9)),
        new(Rgb(0x7A3B3B), Rgb(0xE8B77C), Rgb(0xFBEBDD)),
        new(Rgb(0x3F4D36), Rgb(0xCDB87E), Rgb(0xF1EBD6)),
        new(Rgb(0x2F4A4A), Rgb(0xDCA76A), Rgb(0xEDE6D3)),
        new(Rgb(0xA65345), Rgb(0xF2D2A4), Rgb(0xFFF6E6)),
        new(Rgb(0x5A3E2B), Rgb(0xE3B56A), Rgb(0xF8EEDC)),
        new(Rgb(0x34474D), Rgb(0xE6BB7E), Rgb(0xEFE8D7)),
        new(Rgb(0x6B2F2F), Rgb(0xDDA843), Rgb(0xF8EDD8))
    };

    public static readonly DependencyProperty CoverStyleProperty = DependencyProperty.Register(
        nameof(CoverStyle), typeof(BookCoverStyle), typeof(BookCover),
        new FrameworkPropertyMetadata(BookCoverStyle.Generic, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(BookCover),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AuthorProperty = DependencyProperty.Register(
        nameof(Author), typeof(string), typeof(BookCover),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CoverImagePathProperty = DependencyProperty.Register(
        nameof(CoverImagePath), typeof(string), typeof(BookCover),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCoverImagePathChanged));

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(CornerRadius), typeof(BookCover),
        new FrameworkPropertyMetadata(new CornerRadius(0), FrameworkPropertyMetadataOptions.AffectsRender));

    private ImageSource? _image;

    /// <summary>URL gốc của API để phân giải đường dẫn ảnh tương đối như <c>/covers/...</c> khi bật API.</summary>
    public static Uri? RemoteImageBaseUri { get; set; }

    public BookCoverStyle CoverStyle
    {
        get => (BookCoverStyle)GetValue(CoverStyleProperty);
        set => SetValue(CoverStyleProperty, value);
    }

    public string Title
    {
        get => (string?)GetValue(TitleProperty) ?? string.Empty;
        set => SetValue(TitleProperty, value);
    }

    public string Author
    {
        get => (string?)GetValue(AuthorProperty) ?? string.Empty;
        set => SetValue(AuthorProperty, value);
    }

    /// <summary>Đường dẫn ảnh bìa do người dùng tải lên; để trống thì vẽ bìa thiết kế.</summary>
    public string? CoverImagePath
    {
        get => (string?)GetValue(CoverImagePathProperty);
        set => SetValue(CoverImagePathProperty, value);
    }

    /// <summary>Bo góc từng góc (trái-trên, phải-trên, phải-dưới, trái-dưới).</summary>
    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    private static void OnCoverImagePathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var cover = (BookCover)d;
        cover.LoadImage(e.NewValue as string);
    }

    private void LoadImage(string? path)
    {
        _image = null;
        var uri = ResolveImageUri(path);
        if (uri is null)
        {
            return;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            if (uri.Scheme is "http" or "https")
            {
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            }
            else
            {
                image.CacheOption = BitmapCacheOption.OnLoad;
            }
            image.UriSource = uri;
            image.EndInit();

            if (image.IsDownloading)
            {
                // BitmapImage tải qua HTTP bất đồng bộ: chỉ đóng băng và vẽ lại khi tải xong để tránh Freeze() ném lỗi.
                image.DownloadCompleted += (_, _) =>
                {
                    if (image.CanFreeze)
                    {
                        image.Freeze();
                    }

                    if (ReferenceEquals(_image, image))
                    {
                        InvalidateVisual();
                    }
                };
                image.DownloadFailed += (_, _) =>
                {
                    if (ReferenceEquals(_image, image))
                    {
                        _image = null;
                        InvalidateVisual();
                    }
                };
                _image = image;
                return;
            }

            if (image.CanFreeze)
            {
                image.Freeze();
            }

            _image = image;
        }
        catch (Exception)
        {
            // Đường dẫn hỏng hoặc định dạng không hỗ trợ: quay về bìa thiết kế
            _image = null;
        }
    }

    private static Uri? ResolveImageUri(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var trimmed = path.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absolute))
        {
            return absolute;
        }

        if (trimmed.StartsWith('/') && RemoteImageBaseUri is { } baseUri && Uri.TryCreate(baseUri, trimmed, out var remote))
        {
            return remote;
        }

        return Uri.TryCreate(trimmed, UriKind.RelativeOrAbsolute, out var relative) ? relative : null;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 120 : availableSize.Width;
        var height = double.IsInfinity(availableSize.Height) ? width * DesignHeight / DesignWidth : availableSize.Height;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        dc.PushClip(CreateRoundedRect(new Rect(0, 0, width, height), CornerRadius));

        var readyImage = _image is BitmapSource bs
            ? (!bs.IsDownloading && bs.Width > 0 && bs.Height > 0 ? bs : null)
            : (_image is { Width: > 0, Height: > 0 } ? _image : null);

        if (readyImage != null)
        {
            DrawImageFill(dc, readyImage, width, height);
        }
        else
        {
            var scale = Math.Max(width / DesignWidth, height / DesignHeight);
            var offsetX = (width - DesignWidth * scale) / 2;
            var offsetY = (height - DesignHeight * scale) / 2;
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, offsetX, offsetY));
            DrawDesign(dc);
            dc.Pop();
        }

        dc.Pop();
    }

    private static void DrawImageFill(DrawingContext dc, ImageSource image, double width, double height)
    {
        var scale = Math.Max(width / image.Width, height / image.Height);
        var drawWidth = image.Width * scale;
        var drawHeight = image.Height * scale;
        dc.DrawImage(image, new Rect((width - drawWidth) / 2, (height - drawHeight) / 2, drawWidth, drawHeight));
    }

    // ========================= Bìa thiết kế (toạ độ 300 x 420) =========================

    private void DrawDesign(DrawingContext dc)
    {
        var isGeneric = CoverStyle == BookCoverStyle.Generic;
        var index = isGeneric ? HashIndex(Title) : (int)CoverStyle;
        var p = Palettes[index % Palettes.Length];

        dc.DrawRectangle(Fill(p.Background), null, new Rect(0, 0, DesignWidth, DesignHeight));
        dc.DrawRoundedRectangle(null, Stroke(p.Accent, 1, 0.5), new Rect(12, 12, 276, 396), 6, 6);

        switch (CoverStyle)
        {
            case BookCoverStyle.Algorithms: DrawTree(dc, p); break;
            case BookCoverStyle.Architecture: DrawConcentric(dc, p); break;
            case BookCoverStyle.ArtificialIntelligence: DrawNeuralNetwork(dc, p); break;
            case BookCoverStyle.Database: DrawDatabase(dc, p); break;
            case BookCoverStyle.Economics: DrawSupplyDemand(dc, p); break;
            case BookCoverStyle.OperatingSystems: DrawWindows(dc, p); break;
            case BookCoverStyle.Networking: DrawGlobe(dc, p); break;
            case BookCoverStyle.Culture: DrawDrum(dc, p); break;
            default: DrawGeneric(dc, p); break;
        }

        DrawTitle(dc, p);
        DrawAuthor(dc, p);

        // Gáy sách
        dc.DrawRectangle(Fill(Colors.Black, 0.28), null, new Rect(0, 0, 16, DesignHeight));
        dc.DrawRectangle(Fill(Colors.White, 0.14), null, new Rect(16, 0, 3, DesignHeight));
    }

    private void DrawTitle(DrawingContext dc, Palette p)
    {
        var text = string.IsNullOrWhiteSpace(Title) ? "Bìa sách" : Title;
        var lines = WrapTitle(text, 15);
        var font = TryFindResource("HeadingFontFamily") as FontFamily ?? new FontFamily("Georgia");
        var typeface = new Typeface(font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var brush = Fill(p.Light);

        for (var i = 0; i < lines.Count; i++)
        {
            var formatted = CreateText(lines[i], typeface, 24, brush);
            var baseline = 60 + i * 28;
            dc.DrawText(formatted, new Point(158 - formatted.Width / 2, baseline - formatted.Baseline));
        }
    }

    private void DrawAuthor(DrawingContext dc, Palette p)
    {
        if (string.IsNullOrWhiteSpace(Author))
        {
            return;
        }

        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var brush = Fill(p.Accent);
        const double spacing = 3;

        var glyphs = Author.ToUpperInvariant()
            .Select(c => CreateText(c.ToString(), typeface, 12, brush))
            .ToList();
        var totalWidth = glyphs.Sum(g => g.WidthIncludingTrailingWhitespace) + spacing * (glyphs.Count - 1);
        var x = 158 - totalWidth / 2;
        foreach (var glyph in glyphs)
        {
            dc.DrawText(glyph, new Point(x, 388 - glyph.Baseline));
            x += glyph.WidthIncludingTrailingWhitespace + spacing;
        }
    }

    private FormattedText CreateText(string text, Typeface typeface, double size, Brush brush)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static List<string> WrapTitle(string title, int maxChars)
    {
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in title.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (candidate.Length > maxChars && current.Length > 0)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines.Take(4).ToList();
    }

    private static int HashIndex(string title)
        => title.Aggregate(0, (hash, c) => hash + c);

    // ---- Hình minh họa theo kiểu bìa ----

    private static void DrawTree(DrawingContext dc, Palette p)
    {
        var pen = Stroke(p.Accent, 3);
        var edges = new (double X1, double Y1, double X2, double Y2)[]
        {
            (150, 175, 100, 228), (150, 175, 200, 228), (100, 228, 70, 288),
            (100, 228, 130, 288), (200, 228, 170, 288), (200, 228, 230, 288)
        };
        foreach (var e in edges)
        {
            dc.DrawLine(pen, new Point(e.X1, e.Y1), new Point(e.X2, e.Y2));
        }

        var light = Fill(p.Light);
        var nodes = new (double X, double Y, double R)[]
        {
            (150, 175, 15), (100, 228, 11), (200, 228, 11), (70, 288, 11), (130, 288, 11), (170, 288, 11), (230, 288, 11)
        };
        foreach (var n in nodes)
        {
            dc.DrawEllipse(light, null, new Point(n.X, n.Y), n.R, n.R);
        }
    }

    private static void DrawConcentric(DrawingContext dc, Palette p)
    {
        var pen = Stroke(p.Accent, 3);
        var center = new Point(150, 240);
        foreach (var radius in new[] { 95.0, 68.0, 42.0 })
        {
            dc.DrawEllipse(null, pen, center, radius, radius);
        }

        dc.DrawEllipse(Fill(p.Light), null, center, 18, 18);
        var cross = Stroke(p.Light, 1.5, 0.5);
        dc.DrawLine(cross, new Point(150, 145), new Point(150, 335));
        dc.DrawLine(cross, new Point(55, 240), new Point(245, 240));
    }

    private static void DrawNeuralNetwork(DrawingContext dc, Palette p)
    {
        var layers = new (double X, double[] Ys)[]
        {
            (70, new[] { 195.0, 245.0, 295.0 }),
            (150, new[] { 175.0, 220.0, 265.0, 310.0 }),
            (230, new[] { 215.0, 275.0 })
        };

        var pen = Stroke(p.Accent, 1.6, 0.85);
        for (var i = 0; i < layers.Length - 1; i++)
        {
            foreach (var y1 in layers[i].Ys)
            {
                foreach (var y2 in layers[i + 1].Ys)
                {
                    dc.DrawLine(pen, new Point(layers[i].X, y1), new Point(layers[i + 1].X, y2));
                }
            }
        }

        var light = Fill(p.Light);
        foreach (var layer in layers)
        {
            foreach (var y in layer.Ys)
            {
                dc.DrawEllipse(light, null, new Point(layer.X, y), 10, 10);
            }
        }
    }

    private static void DrawDatabase(DrawingContext dc, Palette p)
    {
        for (var i = 0; i < 3; i++)
        {
            var y = 180 + i * 54;
            var body = new StreamGeometry();
            using (var ctx = body.Open())
            {
                ctx.BeginFigure(new Point(85, y), true, true);
                ctx.LineTo(new Point(85, y + 36), true, false);
                ctx.ArcTo(new Point(215, y + 36), new Size(65, 17), 0, false, SweepDirection.Counterclockwise, true, false);
                ctx.LineTo(new Point(215, y), true, false);
            }

            body.Freeze();
            dc.DrawGeometry(Fill(p.Accent, 0.55 + i * 0.2), null, body);
            dc.DrawEllipse(Fill(p.Light, 0.92), null, new Point(150, y), 65, 17);
        }
    }

    private static void DrawSupplyDemand(DrawingContext dc, Palette p)
    {
        dc.DrawLine(Stroke(p.Light, 2.5), new Point(80, 175), new Point(80, 325));
        dc.DrawLine(Stroke(p.Light, 2.5), new Point(80, 325), new Point(245, 325));
        dc.DrawLine(Stroke(p.Accent, 5), new Point(95, 195), new Point(235, 310));
        dc.DrawLine(Stroke(p.Light, 5, 0.85), new Point(95, 310), new Point(235, 195));

        var dashed = new Pen(Fill(p.Light), 1) { DashStyle = new DashStyle(new double[] { 5, 5 }, 0) };
        dc.DrawLine(dashed, new Point(165, 252), new Point(165, 325));
        dc.DrawLine(dashed, new Point(165, 252), new Point(80, 252));
        dc.DrawEllipse(Fill(p.Accent), Stroke(p.Light, 3), new Point(165, 252), 12, 12);
    }

    private static void DrawWindows(DrawingContext dc, Palette p)
    {
        dc.DrawRoundedRectangle(Fill(p.Accent, 0.55), null, new Rect(70, 175, 140, 100), 10, 10);
        dc.DrawRoundedRectangle(Fill(p.Accent, 0.8), null, new Rect(95, 205, 140, 100), 10, 10);
        dc.DrawRoundedRectangle(Fill(p.Light), null, new Rect(120, 235, 120, 95), 10, 10);
        dc.DrawEllipse(Fill(p.Accent), null, new Point(135, 250), 4, 4);
        dc.DrawEllipse(Fill(p.Accent), null, new Point(148, 250), 4, 4);

        var pen = Stroke(p.Accent, 3, 0.7);
        dc.DrawLine(pen, new Point(135, 275), new Point(225, 275));
        dc.DrawLine(pen, new Point(135, 290), new Point(205, 290));
        dc.DrawLine(pen, new Point(135, 305), new Point(215, 305));
    }

    private static void DrawGlobe(DrawingContext dc, Palette p)
    {
        var pen = Stroke(p.Accent, 2.5);
        var center = new Point(150, 245);
        dc.DrawEllipse(null, pen, center, 82, 82);
        dc.DrawEllipse(null, pen, center, 36, 82);
        dc.DrawLine(pen, new Point(68, 245), new Point(232, 245));
        dc.DrawLine(pen, new Point(80, 205), new Point(220, 205));
        dc.DrawLine(pen, new Point(80, 285), new Point(220, 285));

        var light = Fill(p.Light);
        foreach (var node in new[] { new Point(100, 195), new Point(205, 210), new Point(185, 295), new Point(110, 290), new Point(150, 165) })
        {
            dc.DrawEllipse(light, null, node, 7, 7);
        }
    }

    private static void DrawDrum(DrawingContext dc, Palette p)
    {
        var center = new Point(150, 240);
        var radii = new[] { 92.0, 74.0, 56.0, 38.0 };
        for (var i = 0; i < radii.Length; i++)
        {
            Pen pen;
            if (i == 1)
            {
                pen = new Pen(Fill(p.Light), 5)
                {
                    DashStyle = new DashStyle(new[] { 0.2, 1.8 }, 0),
                    DashCap = PenLineCap.Round
                };
            }
            else
            {
                pen = Stroke(i % 2 == 1 ? p.Light : p.Accent, i % 2 == 1 ? 3 : 5);
            }

            dc.DrawEllipse(null, pen, center, radii[i], radii[i]);
        }

        var rays = Stroke(p.Light, 3);
        for (var k = 0; k < 14; k++)
        {
            var angle = k * Math.PI * 2 / 14;
            dc.DrawLine(
                rays,
                new Point(150 + Math.Cos(angle) * 12, 240 + Math.Sin(angle) * 12),
                new Point(150 + Math.Cos(angle) * 32, 240 + Math.Sin(angle) * 32));
        }
    }

    private static void DrawGeneric(DrawingContext dc, Palette p)
    {
        var pen = Stroke(p.Accent, 3);
        dc.PushTransform(new RotateTransform(12, 150, 240));
        dc.DrawRoundedRectangle(null, pen, new Rect(85, 175, 130, 130), 8, 8);
        dc.Pop();
        dc.PushTransform(new RotateTransform(-8, 150, 240));
        dc.DrawRoundedRectangle(null, pen, new Rect(105, 195, 90, 90), 6, 6);
        dc.Pop();
        dc.DrawEllipse(Fill(p.Light), null, new Point(150, 240), 16, 16);
    }

    // ---- Tiện ích vẽ ----

    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Brush Fill(Color color, double opacity = 1)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity * 255), color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static Pen Stroke(Color color, double thickness, double opacity = 1)
    {
        var pen = new Pen(Fill(color, opacity), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }

    private static Geometry CreateRoundedRect(Rect rect, CornerRadius radius)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(rect.Left + radius.TopLeft, rect.Top), true, true);
            ctx.LineTo(new Point(rect.Right - radius.TopRight, rect.Top), true, false);
            if (radius.TopRight > 0)
            {
                ctx.ArcTo(new Point(rect.Right, rect.Top + radius.TopRight), new Size(radius.TopRight, radius.TopRight), 0, false, SweepDirection.Clockwise, true, false);
            }

            ctx.LineTo(new Point(rect.Right, rect.Bottom - radius.BottomRight), true, false);
            if (radius.BottomRight > 0)
            {
                ctx.ArcTo(new Point(rect.Right - radius.BottomRight, rect.Bottom), new Size(radius.BottomRight, radius.BottomRight), 0, false, SweepDirection.Clockwise, true, false);
            }

            ctx.LineTo(new Point(rect.Left + radius.BottomLeft, rect.Bottom), true, false);
            if (radius.BottomLeft > 0)
            {
                ctx.ArcTo(new Point(rect.Left, rect.Bottom - radius.BottomLeft), new Size(radius.BottomLeft, radius.BottomLeft), 0, false, SweepDirection.Clockwise, true, false);
            }

            ctx.LineTo(new Point(rect.Left, rect.Top + radius.TopLeft), true, false);
            if (radius.TopLeft > 0)
            {
                ctx.ArcTo(new Point(rect.Left + radius.TopLeft, rect.Top), new Size(radius.TopLeft, radius.TopLeft), 0, false, SweepDirection.Clockwise, true, false);
            }
        }

        geometry.Freeze();
        return geometry;
    }
}
