using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace PresentationApp.Helpers;

/// <summary>
/// Converts bool to Visibility.
/// </summary>
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
            return boolValue ? Visibility.Visible : Visibility.Collapsed;
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Visibility visibility)
            return visibility == Visibility.Visible;
        return false;
    }
}

/// <summary>
/// Converts bool to inverse Visibility.
/// </summary>
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
            return boolValue ? Visibility.Collapsed : Visibility.Visible;
        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Visibility visibility)
            return visibility != Visibility.Visible;
        return true;
    }
}

/// <summary>
/// Converts bool to a Background brush. True = success/green, False = default surface.
/// Used to indicate that a tool button is active.
/// </summary>
public class ToolActiveColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new SolidColorBrush(Color.FromRgb(52, 211, 153)); // Success green
        // Default surface for inactive
        return PresentationApp.Services.AppearanceService.Brush("SurfaceBrush"); // SurfaceBrush
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to a Foreground brush. True = white for contrast on green bg,
/// False = the icon's default colored accent.
/// </summary>
public class ToolActiveForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new SolidColorBrush(Colors.White);
        // Inactive: return a muted default
        return PresentationApp.Services.AppearanceService.Brush("TextPrimaryBrush"); // TextPrimary
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to a Background brush for Tool buttons (Congelar/Ocultar/Spotlight/Anotacao).
/// True = success/green when the tool is active, False = default surface.
/// </summary>
public class BoolToActiveBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new SolidColorBrush(Color.FromRgb(52, 211, 153)); // Success green
        // Default surface
        return PresentationApp.Services.AppearanceService.Brush("SurfaceBrush"); // SurfaceBrush
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to Padding: True = larger padding (active state), False = compact (inactive).
/// </summary>
public class StatusPaddingConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new Thickness(20, 12, 20, 12);  // active: bigger margin around text
        return new Thickness(12, 8, 12, 8);        // inactive: compact
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to BorderBrush for status pills. Active = colored border matching the dot color,
/// inactive = subtle border. All pills have the same padding regardless of state.
/// </summary>
public class StatusBorderBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
        {
            // parameter is the dot color hex string (e.g. "#34D399")
            if (parameter is string colorHex && !string.IsNullOrEmpty(colorHex))
            {
                return new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorHex));
            }
            return new SolidColorBrush(Color.FromRgb(52, 211, 153));  // fallback success green
        }
        return new SolidColorBrush(Color.FromRgb(38, 40, 47));        // border-subtle (inactive)
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to Background for status pills. Active = filled surface-raised, inactive = transparent.
/// </summary>
public class StatusBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new SolidColorBrush(Color.FromRgb(31, 33, 38));   // surface-raised
        return PresentationApp.Services.AppearanceService.Brush("SurfaceBrush");       // surface (default)
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to Foreground for status pill text. Active = primary text, inactive = secondary.
/// </summary>
public class StatusTextBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return PresentationApp.Services.AppearanceService.Brush("TextPrimaryBrush");  // text-primary
        return PresentationApp.Services.AppearanceService.Brush("TextSecondaryBrush");     // text-secondary
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to a Foreground brush. True = white (active), False = primary text (inactive).
/// </summary>
public class BoolToActiveForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new SolidColorBrush(Colors.White);
        return PresentationApp.Services.AppearanceService.Brush("TextPrimaryBrush"); // TextPrimary
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts bool to a star color for rating-like controls.
/// True = lit warning orange, False = muted surface gray.
/// </summary>
public class StarRatingBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool active && active)
            return new SolidColorBrush(Color.FromRgb(245, 158, 11));

        return new SolidColorBrush(Color.FromRgb(42, 45, 52));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
