using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Config;
using LIBERO.Services.Theming;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Testing;

/// <summary>Dòng dữ liệu mẫu cho bảng thử nghiệm (chỉ dùng ở Giai đoạn 1).</summary>
public sealed record GalleryBook(string Title, string Author, int Copies, string Status);

/// <summary>
/// ViewModel của cửa sổ thử nghiệm giao diện (Giai đoạn 1).
/// Chỉ phục vụ kiểm tra theme/style; sẽ bỏ hoặc ẩn khi có màn hình nghiệp vụ.
/// </summary>
public sealed class ThemeGalleryViewModel : ViewModelBase
{
    private readonly IThemeService _themeService;

    public ThemeGalleryViewModel(IThemeService themeService)
    {
        _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
        _themeService.ThemeChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsDark));
            OnPropertyChanged(nameof(ThemeLabel));
        };

        ToggleThemeCommand = new RelayCommand(_ => _themeService.Toggle());
    }

    public ICommand ToggleThemeCommand { get; }

    public bool IsDark => _themeService.CurrentTheme == AppTheme.Dark;

    public string ThemeLabel => IsDark ? "Giao diện: Tối" : "Giao diện: Sáng";

    public string DemoModeText => AppConfig.IsDemoMode
        ? "IsDemoMode = true (bản demo, dữ liệu mock)"
        : "IsDemoMode = false";

    public ObservableCollection<GalleryBook> SampleBooks { get; } = new()
    {
        new GalleryBook("Introduction to Algorithms", "Thomas H. Cormen", 7, "Sẵn sàng"),
        new GalleryBook("Clean Architecture", "Robert C. Martin", 1, "Còn ít"),
        new GalleryBook("AI: A Modern Approach", "Stuart Russell", 0, "Hết sách"),
        new GalleryBook("Giáo trình Kinh tế vi mô", "Nguyễn Văn Ngọc", 11, "Sẵn sàng")
    };

    public IReadOnlyList<string> StatusFilters { get; } = new[] { "Tất cả", "Sẵn sàng", "Còn ít", "Hết sách" };

    /// <summary>Danh sách (tên hiển thị, khóa brush) để dựng ô màu trong cửa sổ thử nghiệm.</summary>
    public static IReadOnlyList<(string Name, string BrushKey)> SwatchKeys { get; } = new[]
    {
        ("Primary", "PrimaryBrush"),
        ("Accent", "AccentBrush"),
        ("Gold", "GoldBrush"),
        ("Background", "BackgroundBrush"),
        ("Surface", "SurfaceBrush"),
        ("Text", "TextBrush"),
        ("TextMuted", "TextMutedBrush"),
        ("Line", "LineBrush"),
        ("TableHeader", "TableHeaderBrush"),
        ("Sidebar", "SidebarBrush"),
        ("Success", "SuccessBrush"),
        ("SuccessSoft", "SuccessSoftBrush"),
        ("Warning", "WarningBrush"),
        ("WarningSoft", "WarningSoftBrush"),
        ("Danger", "DangerBrush"),
        ("DangerSoft", "DangerSoftBrush"),
        ("InfoSoft", "InfoSoftBrush"),
        ("HeroGradient", "HeroGradient"),
        ("CoverGradient", "CoverGradient"),
        ("PrimaryButton", "PrimaryButtonBrush"),
        ("GoldButton", "GoldButtonBrush"),
        ("DangerButton", "DangerButtonBrush")
    };

    /// <summary>Toàn bộ khóa icon có trong Resources/Icons.xaml.</summary>
    public IReadOnlyList<string> IconKeys { get; } = new[]
    {
        "info",
        "upload",
        "eye",
        "eyeoff",
        "moon",
        "sun",
        "leaf",
        "home",
        "book",
        "swap",
        "history",
        "shelf",
        "users",
        "chart",
        "sliders",
        "logout",
        "menu",
        "bell",
        "search",
        "heart",
        "clock",
        "check",
        "alert",
        "coin",
        "plus",
        "pencil",
        "trash",
        "x",
        "left",
        "right",
        "down",
        "pin",
        "idcard",
        "barcode",
        "download",
        "file",
        "userplus",
        "image",
        "lock",
        "ret",
        "user",
        "grid",
        "list"
    };
}
