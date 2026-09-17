using System.Globalization;
using System.Windows.Data;

namespace PresentationApp.Infrastructure.Converters;

/// <summary>
/// Converts a canvas-space position (1920x1080) to preview pixels based on the
/// ItemsControl actual size. Used to bind Canvas.Left/Top from LayoutBounds.X/Y.
/// </summary>
public class CanvasPositionConverter : IMultiValueConverter
{
    private const double CanvasWidth = 1920.0;
    private const double CanvasHeight = 1080.0;

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2) return 0.0;
        if (values[0] is not double canvasPos) return 0.0;
        if (values[1] is not double previewWidth || previewWidth <= 0) return 0.0;
        if (values.Length < 3 || values[2] is not double previewHeight || previewHeight <= 0)
        {
            bool legacyVertical = parameter as string == "Y";
            double legacyCanvasSize = legacyVertical ? CanvasHeight : CanvasWidth;
            return canvasPos * (previewWidth / legacyCanvasSize);
        }

        bool isVertical = parameter as string == "Y";
        double scale = Math.Min(previewWidth / CanvasWidth, previewHeight / CanvasHeight);
        double offset = isVertical
            ? (previewHeight - CanvasHeight * scale) / 2.0
            : (previewWidth - CanvasWidth * scale) / 2.0;

        return offset + canvasPos * scale;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts a canvas-space size to preview pixels.
/// </summary>
public class CanvasSizeConverter : IMultiValueConverter
{
    private const double CanvasWidth = 1920.0;
    private const double CanvasHeight = 1080.0;

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2) return 0.0;
        if (values[0] is not double canvasSize) return 0.0;
        if (values[1] is not double previewWidth || previewWidth <= 0) return 0.0;
        if (values.Length < 3 || values[2] is not double previewHeight || previewHeight <= 0)
        {
            bool legacyVertical = parameter as string == "H";
            double legacyBaseCanvasSize = legacyVertical ? CanvasHeight : CanvasWidth;
            return canvasSize * (previewWidth / legacyBaseCanvasSize);
        }

        double scale = Math.Min(previewWidth / CanvasWidth, previewHeight / CanvasHeight);
        return canvasSize * scale;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
