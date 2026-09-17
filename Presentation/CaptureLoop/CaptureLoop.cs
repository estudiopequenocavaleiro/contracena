using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PresentationApp.Capture;
using PresentationApp.Helpers;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;
using PresentationApp.Services;

namespace PresentationApp.Presentation;

public class CaptureLoop
{
    private static CaptureLoop? _instance;
    public static CaptureLoop Instance => _instance ??= new CaptureLoop();

    private readonly DispatcherTimer _timer;
    private readonly PresentationRenderer _renderer;
    private readonly SceneCompositor _compositor;

    private Scene? _scene;
    public Scene? Scene
    {
        get => _scene;
        set
        {
            _scene = value;
            _scene?.RecalculateLayoutBounds();
        }
    }

    private const int CanvasWidth = 1920;
    private const int CanvasHeight = 1080;

    public bool IsRunning => _timer.IsEnabled;

    /// <summary>
    /// Raised on every composite frame. Subscribers: OutputManager, PreviewManager.
    /// </summary>
    public event EventHandler<BitmapSource?>? FrameReady;

    private readonly object _lock = new();
    private bool _captureInProgress;
    private BitmapSource? _lastFrame;
    private DateTime _lastDwmPreviewCapture = DateTime.MinValue;

    private CaptureLoop()
    {
        _renderer = PresentationRenderer.Instance;
        _compositor = SceneCompositor.Instance;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(33),
            IsEnabled = false
        };
        _timer.Tick += OnTick;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (Scene == null) return;

        // If hidden, don't emit frames at all
        if (_renderer.State == PresentationState.Hidden) return;

        if (OutputManager.Instance.IsUsingDwmLive
            && DateTime.UtcNow - _lastDwmPreviewCapture < TimeSpan.FromMilliseconds(50))
        {
            return;
        }

        // If frozen, just re-emit the frozen frame
        if (_renderer.State == PresentationState.Frozen)
        {
            if (_renderer.FrozenFrame != null)
            {
                var frame = BuildOutputFrame(_renderer.FrozenFrame);
                FrameReady?.Invoke(this, frame);
            }
            return;
        }

        // Skip if previous frame is still being processed
        lock (_lock)
        {
            if (_captureInProgress) return;
            _captureInProgress = true;
        }

        var scene = Scene;
        if (OutputManager.Instance.IsUsingDwmLive)
        {
            _lastDwmPreviewCapture = DateTime.UtcNow;
        }

        // Run capture + composite entirely off the Dispatcher thread
        System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                // Capture each source's frame
                foreach (var source in scene.Sources.Where(s => s.IsVisible))
                {
                    try
                    {
                        bool isDwmWindowPreview = OutputManager.Instance.IsUsingDwmLive
                            && source is WindowSource
                            && source.CurrentFrame != null
                            && !IsMostlyBlackFrame(source.CurrentFrame);

                        if (isDwmWindowPreview)
                        {
                            continue;
                        }

                        var capturedFrame = await source.CaptureAsync().ConfigureAwait(false);
                        if (source is WindowSource
                            && (capturedFrame == null || IsMostlyBlackFrame(capturedFrame))
                            && source.CurrentFrame != null
                            && !IsMostlyBlackFrame(source.CurrentFrame))
                        {
                            continue;
                        }

                        source.CurrentFrame = capturedFrame;
                    }
                    catch
                    {
                        if (source.CurrentFrame == null)
                        {
                            source.CurrentFrame = null;
                        }
                    }
                }

                var frame = _compositor.RenderSceneFromCurrentFrames(
                    scene, CanvasWidth, CanvasHeight, applySpotlight: false);

                if (frame == null) return;
                frame = BuildOutputFrame(frame);

                // Fire-and-forget delivery on Dispatcher (no await = no deadlock)
                _ = System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    // Don't overwrite Hidden state
                    if (_renderer.State == PresentationState.Hidden) return;
                    _lastFrame = frame;
                    FrameReady?.Invoke(this, frame);
                });
            }
            finally
            {
                lock (_lock)
                {
                    _captureInProgress = false;
                }
            }
        });
    }

    private static bool IsMostlyBlackFrame(BitmapSource? frame)
    {
        if (frame == null || frame.PixelWidth <= 0 || frame.PixelHeight <= 0) return true;

        try
        {
            BitmapSource sampleSource = frame.Format == PixelFormats.Bgra32
                ? frame
                : new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);

            int brightSamples = 0;
            int totalSamples = 0;
            var pixel = new byte[4];
            int columns = Math.Min(12, Math.Max(1, sampleSource.PixelWidth));
            int rows = Math.Min(8, Math.Max(1, sampleSource.PixelHeight));

            for (int yStep = 0; yStep < rows; yStep++)
            {
                int y = rows == 1 ? sampleSource.PixelHeight / 2 : yStep * (sampleSource.PixelHeight - 1) / (rows - 1);
                for (int xStep = 0; xStep < columns; xStep++)
                {
                    int x = columns == 1 ? sampleSource.PixelWidth / 2 : xStep * (sampleSource.PixelWidth - 1) / (columns - 1);
                    sampleSource.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
                    totalSamples++;

                    int brightness = Math.Max(pixel[0], Math.Max(pixel[1], pixel[2]));
                    if (brightness > 18)
                    {
                        brightSamples++;
                        if (brightSamples >= 3) return false;
                    }
                }
            }

            return totalSamples > 0;
        }
        catch
        {
            return false;
        }
    }

    private BitmapSource BuildOutputFrame(BitmapSource baseFrame)
    {
        BitmapSource frame = baseFrame;

        var annotationsSnapshot = AnnotationManager.Instance.Annotations.ToList();
        var currentSnapshot = AnnotationManager.Instance.CurrentAnnotation;
        var allAnnotations = currentSnapshot != null
            ? annotationsSnapshot.Concat(new[] { currentSnapshot })
            : (IEnumerable<AnnotationBase>)annotationsSnapshot;

        if (allAnnotations.Any())
        {
            frame = CompositeAnnotations(frame, allAnnotations);
        }

        if (SpotlightState.IsEnabled && SpotlightState.ZoomLevel > 1.0)
        {
            frame = _compositor.ApplySpotlightZoom(frame, CanvasWidth, CanvasHeight);
        }

        return frame;
    }

    public void RecalculateLayout()
    {
        Scene?.RecalculateLayoutBounds(CanvasWidth, CanvasHeight);
    }

    /// <summary>
    /// Composites annotations over a frame.
    /// As anotacoes estao em coordenadas 1920x1080 (mesmo espaco logico do frame),
    /// entao desenhamos diretamente.
    /// </summary>
    private BitmapSource CompositeAnnotations(BitmapSource frame, IEnumerable<AnnotationBase> annotations)
    {
        var w = frame.PixelWidth;
        var h = frame.PixelHeight;
        var annotationList = annotations.ToList();

        var drawingVisual = new DrawingVisual();
        using (var context = drawingVisual.RenderOpen())
        {
            // Draw the original frame
            context.DrawImage(frame, new Rect(0, 0, w, h));

            // Draw each annotation
            foreach (var annotation in annotationList)
            {
                if (annotation.Opacity <= 0) continue;

                var brush = new SolidColorBrush(annotation.Color);
                brush.Opacity = annotation.Opacity;
                brush.Freeze();
                var pen = new Pen(brush, annotation.Thickness);
                pen.Freeze();

                switch (annotation)
                {
                    case InkStroke stroke when stroke.Points.Count >= 2:
                        context.DrawGeometry(null, pen, CreateSmoothStrokeGeometry(stroke.Points));
                        break;

                    case ShapeAnnotation shape:
                        DrawShapeAnnotation(context, shape, pen);
                        break;
                }
            }
        }

        var renderTarget = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        renderTarget.Render(drawingVisual);
        renderTarget.Freeze();
        return renderTarget;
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

    private void DrawShapeAnnotation(DrawingContext context, ShapeAnnotation shape, Pen pen)
    {
        var bounds = shape.Bounds;

        switch (shape.Type)
        {
            case AnnotationType.Rectangle:
                context.DrawRectangle(null, pen, bounds);
                break;

            case AnnotationType.Circle:
                context.DrawEllipse(null, pen,
                    new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2),
                    bounds.Width / 2, bounds.Height / 2);
                break;

            case AnnotationType.Arrow:
                var start = shape.StartPoint;
                var end = shape.EndPoint;
                if (!ArrowGeometryHelper.TryCreate(start, end, shape.Thickness, out var shaftEnd, out var head))
                    break;

                var shaftPen = new Pen(pen.Brush, pen.Thickness)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                shaftPen.Freeze();

                context.DrawLine(shaftPen, start, shaftEnd);
                context.DrawGeometry(pen.Brush, null, head);
                break;
        }
    }

    public void Start()
    {
        if (!_timer.IsEnabled)
        {
            LoggingService.Log($"CaptureLoop.Start called, IsEnabled before: false");
            _timer.Start();
            LoggingService.Log("CaptureLoop started");
        }
    }

    public void Stop()
    {
        if (_timer.IsEnabled)
        {
            _timer.Stop();
            LoggingService.Log("CaptureLoop stopped");
        }
    }
}
