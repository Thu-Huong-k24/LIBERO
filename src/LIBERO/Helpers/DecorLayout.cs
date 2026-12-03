namespace LIBERO.Helpers;

public enum DecorKind
{
    Apple,
    Book,
    Stack
}

/// <summary>
/// Một họa tiết nổi của nền động (dữ liệu lấy nguyên từ các thẻ ".di" của HTML prototype).
/// Left/Top theo % bề rộng/chiều cao vùng nền (vw/vh); Width/Height theo px; RotationDeg là góc nghiêng gốc;
/// Dx/Dy/DrDeg là độ dịch (px) và độ xoay thêm tại nửa chu kỳ; PeriodSeconds là chu kỳ (đi rồi về);
/// DelaySeconds âm = đã chạy sẵn một đoạn (khớp "animation-delay" của prototype).
/// </summary>
public readonly record struct DecorItem(
    DecorKind Kind,
    double LeftPercent,
    double TopPercent,
    double Width,
    double Height,
    double RotationDeg,
    double Dx,
    double Dy,
    double DrDeg,
    double PeriodSeconds,
    double DelaySeconds,
    double Opacity);

/// <summary>
/// Bố cục nền động theo prototype: 32 họa tiết nổi (táo: chỉ chế độ sáng; sách và chồng sách: chỉ chế độ tối)
/// và một kính lúp bay chéo màn hình trong 56 giây (".dm", animation "mgv").
/// </summary>
public static class DecorLayout
{
    public static readonly IReadOnlyList<DecorItem> Items = new DecorItem[]
    {
        new(DecorKind.Apple, 7.0, 8.8, 57, 67, 0, 55, 41, 11, 11, -7, 0.25),
        new(DecorKind.Apple, 26.7, 6.8, 38, 44, 13, 39, 36, -9, 17, -13, 0.26),
        new(DecorKind.Apple, 41.4, 14.0, 41, 48, -11, 44, -22, 13, 14, -15, 0.28),
        new(DecorKind.Apple, 52.0, 17.5, 54, 63, -16, -35, 22, -19, 13, -14, 0.28),
        new(DecorKind.Apple, 67.8, 15.7, 45, 53, 2, -47, 28, -15, 9, -6, 0.27),
        new(DecorKind.Apple, 84.2, 7.3, 60, 70, -5, 43, 23, -15, 15, -8, 0.23),
        new(DecorKind.Apple, 8.2, 56.0, 64, 75, 7, 44, 42, -10, 10, -5, 0.21),
        new(DecorKind.Apple, 20.8, 41.2, 40, 47, -6, -49, -34, 8, 11, -13, 0.22),
        new(DecorKind.Apple, 42.4, 59.0, 53, 62, 16, 26, -47, 14, 15, -12, 0.24),
        new(DecorKind.Apple, 57.9, 45.5, 39, 46, 5, -30, -31, 10, 10, -10, 0.25),
        new(DecorKind.Apple, 78.3, 36.9, 55, 64, -20, -52, -41, -9, 12, -12, 0.21),
        new(DecorKind.Apple, 93.0, 42.8, 40, 47, 2, 48, -25, 15, 16, -15, 0.26),
        new(DecorKind.Apple, 5.0, 69.3, 45, 53, -14, 34, 28, -11, 17, -11, 0.21),
        new(DecorKind.Apple, 22.9, 86.4, 40, 47, -19, 23, 51, 22, 11, -11, 0.27),
        new(DecorKind.Apple, 37.4, 80.7, 60, 70, 14, 32, -33, 19, 12, -6, 0.22),
        new(DecorKind.Apple, 58.6, 75.5, 52, 61, -19, -35, 34, -19, 18, -11, 0.25),
        new(DecorKind.Apple, 73.5, 67.9, 50, 59, 2, 23, -24, -15, 12, -10, 0.28),
        new(DecorKind.Apple, 84.1, 71.5, 42, 49, 19, -48, 23, -22, 15, -6, 0.25),
        new(DecorKind.Book, 48.7, 9.4, 64, 49, -7, -34, -36, -20, 18, -10, 0.25),
        new(DecorKind.Stack, 72.1, 13.2, 68, 56, -12, -40, 55, 21, 17, -4, 0.22),
        new(DecorKind.Book, 91.4, 28.9, 61, 47, -19, 29, -27, -10, 16, -3, 0.22),
        new(DecorKind.Stack, 9.2, 45.6, 55, 45, 13, 24, -33, -12, 9, -3, 0.21),
        new(DecorKind.Book, 35.8, 53.5, 84, 65, -19, -46, 50, -19, 13, -14, 0.22),
        new(DecorKind.Stack, 44.6, 38.9, 84, 69, 10, -51, 53, -21, 16, -4, 0.22),
        new(DecorKind.Book, 63.5, 57.9, 78, 60, 8, 22, -45, -11, 13, -3, 0.19),
        new(DecorKind.Stack, 91.5, 39.3, 61, 50, 3, -34, -47, -19, 10, -12, 0.26),
        new(DecorKind.Book, 15.0, 90.5, 83, 64, -6, -45, 39, 11, 14, -10, 0.19),
        new(DecorKind.Stack, 31.9, 75.0, 57, 47, -19, 53, 46, -14, 14, -9, 0.24),
        new(DecorKind.Book, 49.7, 69.6, 84, 65, -13, -24, -34, 8, 11, -8, 0.26),
        new(DecorKind.Stack, 61.7, 90.2, 60, 49, -4, 27, 38, -12, 9, -5, 0.25),
        new(DecorKind.Book, 89.4, 79.3, 79, 61, -3, -23, 23, -9, 13, -3, 0.25),
        new(DecorKind.Stack, 16.4, 15.7, 81, 67, 15, 35, -20, -9, 11, -8, 0.18),
    };

    /// <summary>Kính lúp bay: kích thước, độ mờ và chu kỳ theo prototype (90×95, opacity .3, 56 s, tuyến tính).</summary>
    public const double WandererWidth = 90;
    public const double WandererHeight = 95;
    public const double WandererOpacity = 0.3;
    public const double WandererPeriodSeconds = 56;

    /// <summary>Các mốc của keyframes "mgv" (0/25/50/75/100%): vị trí theo vw/vh và góc xoay (độ).</summary>
    public static readonly (double XPercent, double YPercent, double AngleDeg)[] WandererKeys =
    {
        (-12, 72, -18),
        (24, 18, 10),
        (52, 66, -10),
        (82, 22, 14),
        (108, 70, -18)
    };

    /// <summary>Vị trí tĩnh khi tắt chuyển động (prototype: translate(62vw,58vh) rotate(-12deg)).</summary>
    public static readonly (double XPercent, double YPercent, double AngleDeg) WandererStatic = (62, 58, -12);

    /// <summary>Nội suy tuyến tính vị trí kính lúp tại tiến độ 0..1 của chu kỳ.</summary>
    public static (double XPercent, double YPercent, double AngleDeg) WandererAt(double progress)
    {
        progress = progress - Math.Floor(progress);
        var segments = WandererKeys.Length - 1;
        var scaled = progress * segments;
        var index = Math.Min((int)scaled, segments - 1);
        var t = scaled - index;
        var a = WandererKeys[index];
        var b = WandererKeys[index + 1];
        return (a.XPercent + (b.XPercent - a.XPercent) * t,
                a.YPercent + (b.YPercent - a.YPercent) * t,
                a.AngleDeg + (b.AngleDeg - a.AngleDeg) * t);
    }

    /// <summary>
    /// Tiến độ 0..1 của họa tiết nổi tại thời điểm t (giây): đi 0→1 trong nửa chu kỳ đầu rồi về 1→0 (keyframes 0%,100% / 50%),
    /// mỗi nửa dùng làm mượt "ease-in-out" (smoothstep, gần với cubic-bezier .42,0,.58,1 của CSS).
    /// </summary>
    public static double FloatProgress(double seconds, double periodSeconds, double delaySeconds)
    {
        var phase = ((seconds - delaySeconds) % periodSeconds + periodSeconds) % periodSeconds / periodSeconds;
        var u = phase < 0.5 ? phase * 2 : (1 - phase) * 2;
        return u * u * (3 - 2 * u);
    }
}
