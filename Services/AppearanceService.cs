using System.Windows;
using System.Windows.Media;
using MahApps.Metro.IconPacks;

namespace PresentationApp.Services;

public static class AppearanceService
{
    private static readonly string[] Keys = { "BgBaseBrush", "SurfaceBrush", "SurfaceHoverBrush", "SurfaceRaisedBrush", "BorderSubtleBrush", "TextPrimaryBrush", "TextSecondaryBrush", "TextTertiaryBrush", "ChoiceSelectedBrush", "PreviewBackgroundBrush" };
    private static readonly string[] Dark = { "#0E0F12", "#18191D", "#22242A", "#1F2126", "#26282F", "#E8EAED", "#9BA0A8", "#6B7280", "#35274F", "#1A1A1A" };
    private static readonly string[] Light = { "#F0F2F7", "#FFFFFF", "#E5E9F2", "#F7F8FC", "#C8CFDD", "#192236", "#49566F", "#626F84", "#E7DFFE", "#D7DCE6" };
    private sealed class PaletteEntry : DependencyObject
    {
        public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color), typeof(Color), typeof(PaletteEntry));
        public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }
    }
    private static readonly Dictionary<string, PaletteEntry> Entries = new();
    private static readonly Dictionary<string, SolidColorBrush> BrushesByKey = new();
    public static Brush Brush(string key) => BrushesByKey.TryGetValue(key, out var brush) ? brush : (Brush)Application.Current.FindResource(key);
    public static void Apply()
    {
        var colors = SettingsService.Current.General.Theme == "Light" ? Light : Dark;
        for (int i = 0; i < Keys.Length; i++)
        {
            if (!BrushesByKey.TryGetValue(Keys[i], out var brush))
            {
                Entries[Keys[i]] = new PaletteEntry();
                BrushesByKey[Keys[i]] = brush = new SolidColorBrush();
                System.Windows.Data.BindingOperations.SetBinding(brush, SolidColorBrush.ColorProperty,
                    new System.Windows.Data.Binding(nameof(PaletteEntry.Color)) { Source = Entries[Keys[i]] });
            }
            Entries[Keys[i]].Color = (Color)ColorConverter.ConvertFromString(colors[i]);
            Application.Current.Resources[Keys[i]] = brush;
        }
        foreach (Window window in Application.Current.Windows) ApplyIcons(window);
    }
    public static void ApplyIcons(DependencyObject root)
    {
        if (root is PackIconLucide icon)
        {
            double scale = SettingsService.Current.General.LayoutSize switch { "Compact" => .9, "Medium" => 1.15, _ => 1.35 };
            icon.RenderTransformOrigin = new Point(.5, .5);
            icon.RenderTransform = new ScaleTransform(scale, scale);
        }
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) ApplyIcons(VisualTreeHelper.GetChild(root, i));
    }
}
