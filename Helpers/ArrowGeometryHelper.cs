using System.Windows;
using System.Windows.Media;

namespace PresentationApp.Helpers;

public static class ArrowGeometryHelper
{
    public static bool TryCreate(Point start, Point end, double thickness, out Point shaftEnd, out Geometry head)
    {
        shaftEnd = end;
        head = Geometry.Empty;

        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.1) return false;

        double unitX = dx / length;
        double unitY = dy / length;

        double headLength = Math.Max(18.0, thickness * 4.5);
        headLength = Math.Min(headLength, Math.Max(8.0, length * 0.6));

        double headWidth = Math.Max(14.0, thickness * 3.2);
        headWidth = Math.Min(headWidth, Math.Max(10.0, length * 0.5));

        var baseCenter = new Point(
            end.X - unitX * headLength,
            end.Y - unitY * headLength);

        double perpX = -unitY;
        double perpY = unitX;
        double halfWidth = headWidth / 2.0;

        var baseA = new Point(
            baseCenter.X + perpX * halfWidth,
            baseCenter.Y + perpY * halfWidth);
        var baseB = new Point(
            baseCenter.X - perpX * halfWidth,
            baseCenter.Y - perpY * halfWidth);

        shaftEnd = baseCenter;

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(end, true, true);
            context.LineTo(baseA, true, true);
            context.LineTo(baseB, true, true);
        }

        geometry.Freeze();
        head = geometry;
        return true;
    }
}
