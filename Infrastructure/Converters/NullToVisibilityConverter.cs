using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace PresentationApp.Infrastructure.Converters;

/// <summary>
/// Returns Visible when value is NOT null, Collapsed when value IS null.
/// Used for panels that should show when an item is selected.
/// </summary>
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
