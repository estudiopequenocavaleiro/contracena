using System.Globalization;
using System.Windows.Data;
using PresentationApp.Models;

namespace PresentationApp.Infrastructure.Converters;

/// <summary>
/// Converte string de tempo de tinta para enum InkLifetime.
/// </summary>
public class InkLifetimeStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string str)
        {
            return str switch
            {
                "3 segundos" => InkLifetime.Seconds3,
                "5 segundos" => InkLifetime.Seconds5,
                "10 segundos" => InkLifetime.Seconds10,
                "Permanente" => InkLifetime.Permanent,
                _ => InkLifetime.Permanent
            };
        }
        return InkLifetime.Permanent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is InkLifetime lifetime)
        {
            return lifetime switch
            {
                InkLifetime.Seconds3 => "3 segundos",
                InkLifetime.Seconds5 => "5 segundos",
                InkLifetime.Seconds10 => "10 segundos",
                InkLifetime.Permanent => "Permanente",
                _ => "Permanente"
            };
        }
        return "Permanente";
    }
}
