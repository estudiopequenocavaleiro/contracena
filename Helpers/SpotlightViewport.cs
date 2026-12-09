using System.Windows;
using System.Windows.Media;

namespace PresentationApp.Helpers;

/// <summary>One canvas-space viewport for output, preview and inverse WPF pointer mapping.</summary>
public static class SpotlightViewport
{
    public static Rect Crop(double width, double height, double zoom, double panX, double panY)
    {
        zoom = Math.Clamp(zoom, 1, 5);
        double w = width / zoom, h = height / zoom;
        return new Rect(Math.Clamp((width - w) / 2 - panX, 0, width - w),
            Math.Clamp((height - h) / 2 - panY, 0, height - h), w, h);
    }

    public static Point ZoomAt(Point anchor, double oldZoom, double newZoom, double panX, double panY)
    {
        var old = Crop(1920, 1080, oldZoom, panX, panY);
        double centerX = anchor.X + (old.X + old.Width / 2 - anchor.X) * oldZoom / newZoom;
        double centerY = anchor.Y + (old.Y + old.Height / 2 - anchor.Y) * oldZoom / newZoom;
        return ClampPan(new Point(960 - centerX, 540 - centerY), newZoom);
    }

    public static Point ClampPan(Point pan, double zoom) => new(
        Math.Clamp(pan.X, -(1920 - 1920 / zoom) / 2, (1920 - 1920 / zoom) / 2),
        Math.Clamp(pan.Y, -(1080 - 1080 / zoom) / 2, (1080 - 1080 / zoom) / 2));

    public static Matrix PreviewTransform(Size size, Rect crop, bool expanded)
    {
        if (!expanded || size.Width <= 0 || size.Height <= 0) return Matrix.Identity;
        double scale = Math.Min(size.Width / 1920, size.Height / 1080);
        double x = (size.Width - 1920 * scale) / 2, y = (size.Height - 1080 * scale) / 2;
        double zoom = 1920 / crop.Width;
        return new Matrix(zoom, 0, 0, zoom, x * (1 - zoom) - crop.X * scale * zoom,
            y * (1 - zoom) - crop.Y * scale * zoom);
    }
}
