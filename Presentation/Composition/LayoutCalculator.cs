using System.Windows;
using PresentationApp.Models;

namespace PresentationApp.Presentation;

/// <summary>
/// Calculates layout rectangles for multi-source composition.
/// Pure function: same inputs always produce same outputs.
/// </summary>
public static class LayoutCalculator
{
    private const double DefaultWidth = 1920;
    private const double DefaultHeight = 1080;

    /// <summary>
    /// Calculates layout rectangles for sources based on layout type.
    /// </summary>
    public static Rect[] Calculate(SceneLayout layout, int sourceCount,
        double canvasWidth = DefaultWidth, double canvasHeight = DefaultHeight)
    {
        return layout switch
        {
            SceneLayout.Single => CalculateSingle(sourceCount, canvasWidth, canvasHeight),
            SceneLayout.SideBySide => CalculateSideBySide(sourceCount, canvasWidth, canvasHeight),
            SceneLayout.PIP => CalculatePIP(sourceCount, canvasWidth, canvasHeight),
            SceneLayout.Grid2x2 => CalculateGrid2x2(sourceCount, canvasWidth, canvasHeight),
            SceneLayout.Grid3x3 => CalculateGrid3x3(sourceCount, canvasWidth, canvasHeight),
            _ => CalculateSingle(sourceCount, canvasWidth, canvasHeight)
        };
    }

    private static Rect[] CalculateSingle(int count, double w, double h)
    {
        if (count == 0) return System.Array.Empty<Rect>();

        var rects = new Rect[count];
        rects[0] = new Rect(0, 0, w, h);
        for (int i = 1; i < count; i++)
        {
            rects[i] = new Rect(0, 0, 0, 0);
        }
        return rects;
    }

    private static Rect[] CalculateSideBySide(int count, double w, double h)
    {
        if (count == 0) return System.Array.Empty<Rect>();

        var rects = new Rect[count];
        double halfWidth = w / 2;
        double halfHeight = h / 2;

        if (count == 2)
        {
            // True side-by-side: each gets full height
            rects[0] = new Rect(0, 0, halfWidth, h);
            rects[1] = new Rect(halfWidth, 0, halfWidth, h);
        }
        else
        {
            // 3-4 sources: 2x2 grid
            for (int i = 0; i < count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                rects[i] = new Rect(col * halfWidth, row * halfHeight, halfWidth, halfHeight);
            }
        }
        return rects;
    }

    private static Rect[] CalculatePIP(int count, double w, double h)
    {
        if (count == 0) return System.Array.Empty<Rect>();

        var rects = new Rect[count];
        rects[0] = new Rect(0, 0, w, h); // Main fills canvas

        double pipWidth = w * 0.25;
        double pipHeight = h * 0.25;
        double pipGap = 20;
        double pipStep = 30;

        for (int i = 1; i < count; i++)
        {
            double offset = (i - 1) * pipStep;
            rects[i] = new Rect(
                w - pipWidth - pipGap - offset,
                h - pipHeight - pipGap - offset,
                pipWidth,
                pipHeight);
        }
        return rects;
    }

    private static Rect[] CalculateGrid2x2(int count, double w, double h)
    {
        if (count == 0) return System.Array.Empty<Rect>();

        var rects = new Rect[count];
        double cellWidth = w / 2;
        double cellHeight = h / 2;

        for (int i = 0; i < count; i++)
        {
            int col = i % 2;
            int row = i / 2;
            rects[i] = new Rect(col * cellWidth, row * cellHeight, cellWidth, cellHeight);
        }
        return rects;
    }

    private static Rect[] CalculateGrid3x3(int count, double w, double h)
    {
        if (count == 0) return System.Array.Empty<Rect>();

        var rects = new Rect[count];
        double cellWidth = w / 3;
        double cellHeight = h / 3;

        for (int i = 0; i < count; i++)
        {
            int col = i % 3;
            int row = i / 3;
            rects[i] = new Rect(col * cellWidth, row * cellHeight, cellWidth, cellHeight);
        }
        return rects;
    }
}
