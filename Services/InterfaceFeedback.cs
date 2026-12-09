using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace PresentationApp.Services;

/// <summary>Short visual-only feedback; never animates the captured output or its geometry.</summary>
public static class InterfaceFeedback
{
    private static bool _registered;
    public static void Initialize()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(typeof(MahApps.Metro.IconPacks.PackIconLucide), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => AppearanceService.ApplyIcons((DependencyObject)sender)));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.MouseEnterEvent,
            new MouseEventHandler((sender, _) => Fade((Button)sender, .88)));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.MouseLeaveEvent,
            new MouseEventHandler((sender, _) => Fade((Button)sender, 1)));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.PreviewMouseDownEvent,
            new MouseButtonEventHandler((sender, _) => Fade((Button)sender, .65)), true);
        EventManager.RegisterClassHandler(typeof(Button), Mouse.PreviewMouseUpEvent,
            new MouseButtonEventHandler((sender, _) => Fade((Button)sender, .88)), true);
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is Window window && window.GetType().Namespace == "PresentationApp.Views" && window is not Views.MainWindow)
            {
                window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
                AppearanceService.ApplyIcons(window);
            }
        }));
    }
    private static void Fade(Button button, double opacity)
    {
        if (!button.IsEnabled) return;
        button.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(90)));
    }
}
