using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PresentationApp.Helpers;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;
using PresentationApp.Services;

namespace PresentationApp.Presentation;

public class SceneCompositor
{
    private static SceneCompositor? _instance;
    public static SceneCompositor Instance => _instance ??= new SceneCompositor();

    private SceneCompositor() { }

    /// <summary>
    /// Synchronous version — calls RenderSceneAsync internally.
    /// </summary>
    public BitmapSource? RenderScene(Scene scene, int canvasWidth, int canvasHeight)
    {
        return RenderSceneAsync(scene, canvasWidth, canvasHeight).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Synchronous version with annotations.
    /// </summary>
    public BitmapSource? RenderSceneWithAnnotations(
        Scene scene, int canvasWidth, int canvasHeight,
        IEnumerable<AnnotationBase>? annotations)
    {
        var frame = RenderScene(scene, canvasWidth, canvasHeight);
        if (frame == null) return null;

        if (annotations != null && annotations.Any())
        {
            return CompositeAnnotations(frame, annotations);
        }

        return frame;
    }

    /// <summary>
    /// Async version with annotations.
    /// </summary>
    public async System.Threading.Tasks.Task<BitmapSource?> RenderSceneWithAnnotationsAsync(
        Scene scene, int canvasWidth, int canvasHeight,
        IEnumerable<AnnotationBase>? annotations)
    {
        var frame = await RenderSceneAsync(scene, canvasWidth, canvasHeight);
        if (frame == null) return null;

        if (annotations != null && annotations.Any())
        {
            return await System.Threading.Tasks.Task.Run(() =>
                CompositeAnnotations(frame, annotations));
        }

        return frame;
    }

    /// <summary>
    /// Fully async: captures and composites off the UI thread.
    /// Returns the composite BitmapSource.
    /// </summary>
    public async System.Threading.Tasks.Task<BitmapSource?> RenderSceneAsync(
        Scene scene, int canvasWidth, int canvasHeight, bool applySpotlight = true)
    {
        if (scene == null) return null;

        var visibleSources = scene.Sources
            .Where(s => s.IsVisible)
            .OrderBy(s => s.ZIndex)
            .ToList();

        if (visibleSources.Count == 0)
        {
            return await System.Threading.Tasks.Task.Run(() =>
                CreateBlackFrame(canvasWidth, canvasHeight)).ConfigureAwait(false);
        }

        // Capture frames in parallel on thread pool
        var frames = new List<(SourceBase Source, BitmapSource? Frame)>();
        foreach (var source in visibleSources)
        {
            try
            {
                var frame = await source.CaptureAsync().ConfigureAwait(false);
                frames.Add((source, frame));
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Capture failed for {source.Name}", ex);
                frames.Add((source, null));
            }
        }

        // Composite on background thread (no WPF Dispatcher needed)
        return await System.Threading.Tasks.Task.Run(() =>
            CompositeFrames(frames, canvasWidth, canvasHeight, applySpotlight)).ConfigureAwait(false);
    }

    public BitmapSource? RenderSceneFromCurrentFrames(
        Scene scene, int canvasWidth, int canvasHeight, bool applySpotlight = true)
    {
        if (scene == null) return null;

        var frames = scene.Sources
            .Where(s => s.IsVisible)
            .OrderBy(s => s.ZIndex)
            .Select(s => (Source: s, Frame: s.CurrentFrame))
            .ToList();

        if (frames.Count == 0)
        {
            return CreateBlackFrame(canvasWidth, canvasHeight);
        }

        return CompositeFrames(frames, canvasWidth, canvasHeight, applySpotlight);
    }

    private BitmapSource CompositeFrames(List<(SourceBase Source, BitmapSource? Frame)> frames,
        int canvasWidth, int canvasHeight, bool applySpotlight)
    {
        var drawingVisual = new DrawingVisual();

        using (var drawingContext = drawingVisual.RenderOpen())
        {
            drawingContext.DrawRectangle(Brushes.Black, null, new Rect(0, 0, canvasWidth, canvasHeight));

            foreach (var (source, frame) in frames)
            {
                if (frame == null) continue;
                var layoutBounds = source.LayoutBounds;
                if (layoutBounds.Width <= 0 || layoutBounds.Height <= 0) continue;

                var destRect = GetScaledRect(frame, layoutBounds);
                drawingContext.DrawImage(frame, destRect);
            }
        }

        var renderBitmap = new RenderTargetBitmap(
            canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        renderBitmap.Render(drawingVisual);
        renderBitmap.Freeze();

        // Apply spotlight zoom if enabled
        if (applySpotlight && SpotlightState.IsEnabled && SpotlightState.ZoomLevel > 1.0)
        {
            return ApplySpotlightZoom(renderBitmap, canvasWidth, canvasHeight);
        }

        return renderBitmap;
    }

    /// <summary>
    /// Aplica zoom do spotlight cortando e amplificando o centro do frame.
    /// Mesma fórmula do PreviewCanvas (clip no mesmo cropX/cropY).
    /// </summary>
    public BitmapSource ApplySpotlightZoom(BitmapSource source, int canvasWidth, int canvasHeight)
    {
        double zoom = SpotlightState.ZoomLevel;

        // Calcula a área do viewport no canvas 1920x1080.
        // Mesma fórmula do PreviewCanvas:
        //   cropX = (W - W/zoom) / 2 - PanX
        //   cropY = (H - H/zoom) / 2 - PanY
        double cropWidth = canvasWidth / zoom;
        double cropHeight = canvasHeight / zoom;
        double cropX = (canvasWidth - cropWidth) / 2.0 - SpotlightState.PanX;
        double cropY = (canvasHeight - cropHeight) / 2.0 - SpotlightState.PanY;

        // Clamp para não sair dos limites
        cropX = Math.Max(0, Math.Min(canvasWidth - cropWidth, cropX));
        cropY = Math.Max(0, Math.Min(canvasHeight - cropHeight, cropY));

        // Recorta a área do viewport
        var croppedBitmap = new CroppedBitmap(source, new Int32Rect(
            (int)cropX, (int)cropY,
            (int)cropWidth, (int)cropHeight));

        // Amplia para o tamanho original
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, canvasWidth, canvasHeight));
            dc.DrawImage(croppedBitmap, new Rect(0, 0, canvasWidth, canvasHeight));
        }

        var result = new RenderTargetBitmap(canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// Renders one temporary frame for a scene transition. The normal live path
    /// returns to DWM thumbnails immediately after the transition completes.
    /// </summary>
    public BitmapSource RenderTransitionFrame(
        BitmapSource fromFrame,
        BitmapSource toFrame,
        double progress,
        string transition)
    {
        progress = Math.Clamp(progress, 0.0, 1.0);

        // Endpoints must match the normal output exactly, including letterboxing.
        if (progress <= 0.0) return fromFrame;
        if (progress >= 1.0) return toFrame;

        var width = toFrame.PixelWidth > 0 ? toFrame.PixelWidth : fromFrame.PixelWidth;
        var height = toFrame.PixelHeight > 0 ? toFrame.PixelHeight : fromFrame.PixelHeight;
        if (width <= 0 || height <= 0) return toFrame;

        return transition switch
        {
            "Corte" => RenderSoftCutTransition(fromFrame, toFrame, progress, width, height),
            "Zoom" => RenderZoomTransition(fromFrame, toFrame, progress, width, height),
            "Slide" => RenderSlideTransition(fromFrame, toFrame, progress, width, height),
            _ => RenderFadeTransition(fromFrame, toFrame, progress, width, height)
        };
    }

    private static BitmapSource RenderFadeTransition(
        BitmapSource fromFrame,
        BitmapSource toFrame,
        double progress,
        int width,
        int height)
    {
        var eased = SmoothStep(progress);
        return RenderTransition(width, height, dc =>
        {
            var bounds = new Rect(0, 0, width, height);
            // Keep an opaque base: fading both layers exposes the black background.
            DrawImage(dc, fromFrame, bounds, 1.0);
            DrawImage(dc, toFrame, bounds, eased);
        });
    }

    private static BitmapSource RenderSoftCutTransition(
        BitmapSource fromFrame,
        BitmapSource toFrame,
        double progress,
        int width,
        int height)
    {
        var quickBlend = Math.Clamp((progress - 0.40) / 0.20, 0.0, 1.0);
        return RenderFadeTransition(fromFrame, toFrame, quickBlend, width, height);
    }

    private static BitmapSource RenderZoomTransition(
        BitmapSource fromFrame,
        BitmapSource toFrame,
        double progress,
        int width,
        int height)
    {
        var eased = SmoothStep(progress);
        return RenderTransition(width, height, dc =>
        {
            DrawImage(dc, fromFrame, CenteredScaleRect(width, height, 1.0 + 0.06 * eased), 1.0);
            DrawImage(dc, toFrame, CenteredScaleRect(width, height, 1.06 - 0.06 * eased), eased);
        });
    }

    private static BitmapSource RenderSlideTransition(
        BitmapSource fromFrame,
        BitmapSource toFrame,
        double progress,
        int width,
        int height)
    {
        var eased = SmoothStep(progress);
        return RenderTransition(width, height, dc =>
        {
            dc.DrawImage(fromFrame, new Rect(-width * 0.35 * eased, 0, width, height));
            dc.DrawImage(toFrame, new Rect(width * (1.0 - eased), 0, width, height));
        });
    }

    private static BitmapSource RenderTransition(int width, int height, Action<DrawingContext> draw)
    {
        var bounds = new Rect(0, 0, width, height);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, bounds);
            draw(dc);
        }

        var result = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    private static void DrawImage(DrawingContext dc, BitmapSource frame, Rect rect, double opacity)
    {
        if (opacity <= 0.001) return;

        dc.PushOpacity(Math.Clamp(opacity, 0.0, 1.0));
        dc.DrawImage(frame, rect);
        dc.Pop();
    }

    private static Rect CenteredScaleRect(int width, int height, double scale)
    {
        var scaledWidth = width * scale;
        var scaledHeight = height * scale;
        return new Rect((width - scaledWidth) / 2.0, (height - scaledHeight) / 2.0, scaledWidth, scaledHeight);
    }

    private static double SmoothStep(double value)
    {
        value = Math.Clamp(value, 0.0, 1.0);
        return value * value * (3.0 - 2.0 * value);
    }
    private Rect GetScaledRect(BitmapSource source, Rect destBounds)
    {
        double sourceWidth = source.PixelWidth;
        double sourceHeight = source.PixelHeight;
        double destWidth = destBounds.Width;
        double destHeight = destBounds.Height;

        if (sourceWidth <= 0 || sourceHeight <= 0) return destBounds;

        double scaleX = destWidth / sourceWidth;
        double scaleY = destHeight / sourceHeight;
        double scale = System.Math.Min(scaleX, scaleY);

        double scaledWidth = sourceWidth * scale;
        double scaledHeight = sourceHeight * scale;
        double offsetX = destBounds.X + (destWidth - scaledWidth) / 2;
        double offsetY = destBounds.Y + (destHeight - scaledHeight) / 2;

        return new Rect(offsetX, offsetY, scaledWidth, scaledHeight);
    }

    private BitmapSource CreateBlackFrame(int width, int height)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Composita as anotações sobre o frame.
    /// </summary>
    private BitmapSource CompositeAnnotations(BitmapSource frame, IEnumerable<AnnotationBase> annotations)
    {
        var width = frame.PixelWidth;
        var height = frame.PixelHeight;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // Desenha o frame
            dc.DrawImage(frame, new Rect(0, 0, width, height));

            // Desenha cada anotação
            foreach (var annotation in annotations)
            {
                DrawAnnotation(dc, annotation);
            }
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Desenha uma anotação no contexto.
    /// </summary>
    private void DrawAnnotation(DrawingContext dc, AnnotationBase annotation)
    {
        if (annotation.Opacity <= 0) return;

        var brush = new SolidColorBrush(annotation.Color);
        brush.Opacity = annotation.Opacity;
        brush.Freeze();
        var pen = new Pen(brush, annotation.Thickness);
        pen.Freeze();

        switch (annotation)
        {
            case InkStroke stroke:
                DrawInkStroke(dc, stroke, pen);
                break;
            case ShapeAnnotation shape:
                DrawShape(dc, shape, pen);
                break;
        }
    }

    private void DrawInkStroke(DrawingContext dc, InkStroke stroke, Pen pen)
    {
        if (stroke.Points.Count < 2) return;

        dc.DrawGeometry(null, pen, CreateSmoothStrokeGeometry(stroke.Points));
    }

    private static Geometry CreateSmoothStrokeGeometry(IReadOnlyList<Point> points)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], false, false);
            if (points.Count == 2)
            {
                context.LineTo(points[1], true, true);
            }
            else
            {
                for (int i = 1; i < points.Count - 1; i++)
                {
                    var mid = new Point(
                        (points[i].X + points[i + 1].X) / 2.0,
                        (points[i].Y + points[i + 1].Y) / 2.0);
                    context.QuadraticBezierTo(points[i], mid, true, true);
                }
                context.LineTo(points[^1], true, true);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private void DrawShape(DrawingContext dc, ShapeAnnotation shape, Pen pen)
    {
        var bounds = shape.Bounds;

        switch (shape.Type)
        {
            case AnnotationType.Rectangle:
                dc.DrawRectangle(null, pen, bounds);
                break;

            case AnnotationType.Circle:
                var center = shape.Center;
                var radius = shape.Radius;
                dc.DrawEllipse(null, pen, center, radius, radius);
                break;

            case AnnotationType.Arrow:
                DrawArrow(dc, shape, pen);
                break;
        }
    }

    private void DrawArrow(DrawingContext dc, ShapeAnnotation shape, Pen pen)
    {
        var start = shape.StartPoint;
        var end = shape.EndPoint;
        if (!ArrowGeometryHelper.TryCreate(start, end, shape.Thickness, out var shaftEnd, out var head))
            return;

        var shaftPen = new Pen(pen.Brush, pen.Thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        shaftPen.Freeze();

        dc.DrawLine(shaftPen, start, shaftEnd);
        dc.DrawGeometry(pen.Brush, null, head);
    }
}
