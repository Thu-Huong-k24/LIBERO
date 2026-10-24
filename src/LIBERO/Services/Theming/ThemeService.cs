using System.Windows;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;

namespace LIBERO.Services.Theming;

public enum AppTheme
{
    Light,
    Dark
}

/// <summary>
/// Đổi giao diện sáng/tối lúc đang chạy.
/// </summary>
public interface IThemeService
{
    AppTheme CurrentTheme { get; }

    event EventHandler? ThemeChanged;

    void Apply(AppTheme theme);

    void Toggle();

    /// <summary>Áp dụng theme theo cài đặt "chế độ ứng dụng" của Windows.</summary>
    void ApplySystemTheme();
}

/// <summary>
/// Thay thế ResourceDictionary Resources/Themes/Colors.*.xaml trong Application.Resources
/// và đồng bộ theme nền của MaterialDesignThemes (base sáng/tối, màu chủ đạo = Accent, phụ = Gold).
/// Mọi style của LIBERO dùng DynamicResource nên tự cập nhật.
/// </summary>
public sealed class ThemeService : IThemeService
{
    private const string ThemeDictionaryMarker = "Themes/Colors.";

    private static readonly Uri LightUri = new("pack://application:,,,/Resources/Themes/Colors.Light.xaml", UriKind.Absolute);
    private static readonly Uri DarkUri = new("pack://application:,,,/Resources/Themes/Colors.Dark.xaml", UriKind.Absolute);

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public event EventHandler? ThemeChanged;

    public void Apply(AppTheme theme)
    {
        var merged = Application.Current.Resources.MergedDictionaries;
        var replacement = new ResourceDictionary
        {
            Source = theme == AppTheme.Dark ? DarkUri : LightUri
        };

        var index = FindThemeDictionaryIndex(merged);
        if (index >= 0)
        {
            merged.RemoveAt(index);
            merged.Insert(index, replacement);
        }
        else
        {
            merged.Add(replacement);
        }

        ApplyMaterialDesignTheme(theme);

        var changed = CurrentTheme != theme;
        CurrentTheme = theme;
        if (changed)
        {
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Toggle()
    {
        Apply(CurrentTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark);
    }

    public void ApplySystemTheme()
    {
        Apply(IsWindowsAppThemeDark() ? AppTheme.Dark : AppTheme.Light);
    }

    private static int FindThemeDictionaryIndex(IList<ResourceDictionary> dictionaries)
    {
        for (var i = 0; i < dictionaries.Count; i++)
        {
            var source = dictionaries[i].Source?.OriginalString;
            if (source != null && source.Contains(ThemeDictionaryMarker, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static void ApplyMaterialDesignTheme(AppTheme theme)
    {
        var dark = theme == AppTheme.Dark;
        var accent = dark ? Color.FromRgb(0xE0, 0xA0, 0x6A) : Color.FromRgb(0xA9, 0x78, 0x52);
        var gold = dark ? Color.FromRgb(0xED, 0xBE, 0x6C) : Color.FromRgb(0xC4, 0x9A, 0x5A);

        var helper = new PaletteHelper();
        var materialTheme = helper.GetTheme();
        materialTheme.SetBaseTheme(dark ? BaseTheme.Dark : BaseTheme.Light);
        materialTheme.SetPrimaryColor(accent);
        materialTheme.SetSecondaryColor(gold);
        helper.SetTheme(materialTheme);
    }

    private static bool IsWindowsAppThemeDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
