using LIBERO.Helpers;
using static LIBERO.LogicTests.T;

namespace LIBERO.LogicTests;

/// <summary>Kiểm thử phần tính toán của nền động (không cần WPF): dữ liệu bố cục theo prototype và công thức chuyển động.</summary>
public static class DecorLayoutTests
{
    public static void RunAll()
    {
        Group("Nền động · Dữ liệu bố cục theo prototype");
        var items = DecorLayout.Items;
        Eq(32, items.Count, "32 họa tiết nổi như prototype");
        Eq(18, items.Count(i => i.Kind == DecorKind.Apple), "18 quả táo (chế độ sáng, khớp prototype)");
        Eq(7, items.Count(i => i.Kind == DecorKind.Book), "7 cuốn sách (chế độ tối)");
        Eq(7, items.Count(i => i.Kind == DecorKind.Stack), "7 chồng sách (chế độ tối)");
        Check(items.All(i => i.LeftPercent is >= 0 and <= 100 && i.TopPercent is >= 0 and <= 100), "vị trí nằm trong khung (0-100%)");
        Check(items.All(i => i.Opacity is > 0 and < 0.5), "độ mờ nhẹ (<0.5) để không át nội dung");
        Check(items.All(i => i.PeriodSeconds is >= 9 and <= 18), "chu kỳ 9-18 giây (chuyển động chậm)");
        Check(items.All(i => Math.Abs(i.Dx) <= 60 && Math.Abs(i.Dy) <= 60), "độ dịch tối đa 60px (không bay xa)");

        Group("Nền động · Chuyển động nổi (ease-in-out, đi rồi về)");
        Eq(0.0, DecorLayout.FloatProgress(0, 12, 0), "t=0 ở vị trí gốc");
        Eq(1.0, DecorLayout.FloatProgress(6, 12, 0), "nửa chu kỳ: dịch tối đa");
        Check(Math.Abs(DecorLayout.FloatProgress(12, 12, 0)) < 1e-9, "hết chu kỳ: về vị trí gốc");
        Check(Math.Abs(DecorLayout.FloatProgress(3, 12, 0) - 0.5) < 1e-9, "1/4 chu kỳ: ở giữa (smoothstep)");
        Check(DecorLayout.FloatProgress(1, 12, 0) < DecorLayout.FloatProgress(2, 12, 0), "nửa đầu chu kỳ tăng dần");
        Check(DecorLayout.FloatProgress(8, 12, 0) > DecorLayout.FloatProgress(10, 12, 0), "nửa sau chu kỳ giảm dần");
        Check(Math.Abs(DecorLayout.FloatProgress(0, 11, -7) - DecorLayout.FloatProgress(7, 11, 0)) < 1e-9, "delay âm = đã chạy sẵn một đoạn (khớp animation-delay)");
        var all = Enumerable.Range(0, 2000).Select(k => DecorLayout.FloatProgress(k * 0.05, 14, -5)).ToList();
        Check(all.All(v => v is >= 0 and <= 1), "tiến độ luôn trong [0,1]");

        Group("Nền động · Kính lúp bay (56 s, tuyến tính)");
        Eq(56.0, DecorLayout.WandererPeriodSeconds, "chu kỳ 56 giây");
        var start = DecorLayout.WandererAt(0);
        Check(start.XPercent == -12 && start.YPercent == 72 && start.AngleDeg == -18, "0%: bắt đầu ngoài mép trái");
        var quarter = DecorLayout.WandererAt(0.25);
        Check(Math.Abs(quarter.XPercent - 24) < 1e-9 && Math.Abs(quarter.YPercent - 18) < 1e-9 && Math.Abs(quarter.AngleDeg - 10) < 1e-9, "25%: đúng mốc keyframe");
        var mid = DecorLayout.WandererAt(0.125);
        Check(Math.Abs(mid.XPercent - 6) < 1e-9 && Math.Abs(mid.YPercent - 45) < 1e-9 && Math.Abs(mid.AngleDeg - (-4)) < 1e-9, "nội suy tuyến tính giữa hai mốc");
        var wrap = DecorLayout.WandererAt(1.0);
        Check(wrap.XPercent == -12 && wrap.YPercent == 72, "hết chu kỳ quay lại điểm đầu (lặp vô hạn)");
        var nearEnd = DecorLayout.WandererAt(0.9999);
        Check(nearEnd.XPercent > 100, "cuối chu kỳ ở ngoài mép phải");
        Check(DecorLayout.WandererStatic == (62, 58, -12), "trạng thái tĩnh (giảm chuyển động) theo prototype");
    }
}
