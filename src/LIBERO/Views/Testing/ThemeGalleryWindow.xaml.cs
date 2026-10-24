using System.Windows;
using System.Windows.Controls;
using LIBERO.ViewModels.Testing;

namespace LIBERO.Views.Testing;

public partial class ThemeGalleryWindow : Window
{
    public ThemeGalleryWindow()
    {
        InitializeComponent();
        DataContext = new ThemeGalleryViewModel(App.ThemeManager);
        BuildSwatches();
    }

    // Ô màu dùng SetResourceReference (tương đương DynamicResource) để đổi màu khi đổi sáng/tối.
    private void BuildSwatches()
    {
        foreach (var (name, brushKey) in ThemeGalleryViewModel.SwatchKeys)
        {
            var box = new Border
            {
                Width = 96,
                Height = 56,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1)
            };
            box.SetResourceReference(Border.BackgroundProperty, brushKey);
            box.SetResourceReference(Border.BorderBrushProperty, "LineBrush");

            var label = new TextBlock
            {
                Text = name,
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");

            var item = new StackPanel
            {
                Width = 96,
                Margin = new Thickness(0, 0, 12, 12)
            };
            item.Children.Add(box);
            item.Children.Add(label);

            SwatchPanel.Children.Add(item);
        }
    }
}
