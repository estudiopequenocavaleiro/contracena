using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PresentationApp.Models;
using PresentationApp.Presentation;
using PresentationApp.Services;
using PresentationApp.ViewModels;
using PresentationApp.Views;

internal static class Program
{
    private static int _checks;

    [STAThread]
    private static void Main()
    {
        var app = new PresentationApp.App();
        app.InitializeComponent();
        SettingsService.Initialize(new PresentationApp.Settings.AppSettings());
        var output = Path.GetFullPath(Path.Combine("TestResults", "RenderingChecks"));
        Directory.CreateDirectory(output);
        if (Environment.GetCommandLineArgs().Contains("--native"))
        {
            NativeCaptureChecks.Run(output);
            return;
        }

        CheckAspectRatios();
        CheckTransitions();
        CheckDelayedCapture();
        CheckControls(output);
        Console.WriteLine($"PASS: {_checks} rendering and interaction checks. Images: {output}");
    }

    private static void CheckAspectRatios()
    {
        foreach (var size in new[] { new Size(1920, 1080), new Size(1024, 768), new Size(1280, 720), new Size(800, 1200) })
        {
            var source = SolidFrame((int)size.Width, (int)size.Height, Colors.White);
            var scene = new Scene();
            scene.Sources.Add(new TestSource(source));
            var frame = SceneCompositor.Instance.RenderSceneFromCurrentFrames(scene, 1920, 1080, false)!;
            var ratio = Math.Min(1920 / size.Width, 1080 / size.Height);
            var expected = new Rect((1920 - size.Width * ratio) / 2, (1080 - size.Height * ratio) / 2,
                size.Width * ratio, size.Height * ratio);
            var pixels = Pixels(frame);
            var left = 1920;
            var top = 1080;
            var right = -1;
            var bottom = -1;
            for (int y = 0; y < 1080; y++)
            for (int x = 0; x < 1920; x++)
            {
                if (pixels[(y * 1920 + x) * 4] < 128) continue;
                left = Math.Min(left, x); top = Math.Min(top, y);
                right = Math.Max(right, x); bottom = Math.Max(bottom, y);
            }
            Check(Math.Abs(left - expected.Left) <= 1 && Math.Abs(top - expected.Top) <= 1
                && Math.Abs(right + 1 - expected.Right) <= 1 && Math.Abs(bottom + 1 - expected.Bottom) <= 1,
                $"Preserve aspect ratio for {size}");
        }

        var window = new DwmPresentationWindow();
        var image = (Image)window.FindName("FrameLayer");
        var grid = (Grid)window.Content;
        window.SetFrame(SolidFrame(1920, 1080, Colors.White));
        foreach (var size in new[] { new Size(960, 540), new Size(1024, 768), new Size(2560, 1080) })
        {
            grid.Measure(size);
            grid.Arrange(new Rect(size));
            grid.UpdateLayout();
            Check(image.Stretch == Stretch.Uniform, "Output uses published aspect-fit behavior");
            var expectedRatio = Math.Min(size.Width / 1920, size.Height / 1080);
            Check(Math.Abs(image.ActualWidth - 1920 * expectedRatio) < 1
                && Math.Abs(image.ActualHeight - 1080 * expectedRatio) < 1, $"Output fit at {size}");
        }
    }

    private static void CheckTransitions()
    {
        var compositor = SceneCompositor.Instance;
        var white = SolidFrame(320, 180, Colors.White);
        var red = SolidFrame(320, 180, Colors.Red);
        foreach (var effect in new[] { "Fade", "Corte", "Zoom", "Slide" })
        {
            Check(ReferenceEquals(white, compositor.RenderTransitionFrame(white, red, 0, effect)), $"{effect} starts on old frame");
            Check(ReferenceEquals(red, compositor.RenderTransitionFrame(white, red, 1, effect)), $"{effect} ends on new frame");
            foreach (var progress in new[] { 0.01, 0.25, 0.5, 0.75, 0.99 })
            {
                var result = compositor.RenderTransitionFrame(white, white, progress, effect);
                var pixels = Pixels(result);
                // Interior corners catch margins; the center catches darkening during cross-fades.
                foreach (var (x, y) in new[] { (2, 2), (317, 2), (2, 177), (317, 177), (160, 90) })
                {
                    var offset = (y * result.PixelWidth + x) * 4;
                    Check(pixels[offset] >= 253 && pixels[offset + 1] >= 253 && pixels[offset + 2] >= 253,
                        $"{effect} at {progress}: no black exposure at ({x}, {y})");
                }
            }
        }
    }

    private static void CheckDelayedCapture()
    {
        var loop = CaptureLoop.Instance;
        var renderer = PresentationRenderer.Instance;
        renderer.SetIdle();
        var old = new DelayedSource();
        var oldScene = new Scene();
        oldScene.Sources.Add(old);
        loop.Scene = oldScene;
        int delivered = 0;
        EventHandler<BitmapSource?> handler = (_, _) => delivered++;
        loop.FrameReady += handler;

        Tick(loop);
        PumpUntil(() => old.Started, "Delayed capture starts");
        var next = new Scene();
        next.Sources.Add(new TestSource(SolidFrame(32, 18, Colors.White)));
        loop.Scene = next;
        old.Complete(SolidFrame(32, 18, Colors.Red));
        PumpUntil(() => !CaptureBusy(loop), "Old capture finishes");
        Pump();
        Check(delivered == 0, "Reject old scene frame after scene switch");

        Tick(loop);
        PumpUntil(() => delivered > 0, "Idle preview still receives new scene frames");
        Check(delivered == 1, "Deliver the new scene exactly once");
        loop.FrameReady -= handler;
        loop.Scene = null;
    }

    private static void CheckControls(string output)
    {
        var window = new MainWindow();
        var vm = (MainViewModel)window.DataContext;
        var root = (Grid)window.Content;
        foreach (var size in new[] { new Size(1100, 660), new Size(800, 460) })
        {
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            Save(root, size, Path.Combine(output, $"controls-{size.Width}.png"));
        }

        var palette = Descendants<AnnotationStyleControls>(root).Single();
        var buttons = Descendants<Button>(palette).Where(b => b.CommandParameter is string s && s.StartsWith("#")).ToList();
        Check(buttons.Count == 9, "Nine circular color swatches");
        foreach (var button in buttons)
        {
            button.Command.Execute(button.CommandParameter);
            palette.UpdateLayout();
            Check(buttons.Count(b => Equals(b.Tag, true)) == 1 && Equals(button.Tag, true), "Exactly one selected color");
            Check(button.BorderBrush is SolidColorBrush ring && button.Background is SolidColorBrush swatch
                && ring.Color == swatch.Color, "Selected color has a visible matching ring");
        }
        var slider = (Slider)palette.FindName("ThicknessSlider");
        slider.Value = 9;
        Check(vm.AnnotationThickness == 9 && AnnotationState.CurrentThickness == 9, "Thickness binding reaches drawing state");
        vm.SelectAnnotationColorCommand.Execute("#8B5CF6");
        vm.AnnotationThickness = 3;
        var transitions = Descendants<SceneTransitionControls>(root).Single();
        foreach (var button in Descendants<Button>(transitions))
        {
            button.Command.Execute(button.CommandParameter);
            transitions.UpdateLayout();
            Check(Equals(button.Tag, true), $"Transition option selectable: {button.CommandParameter}");
            Check(button.BorderBrush is SolidColorBrush border && border.Color == (Color)ColorConverter.ConvertFromString("#A78BFA"),
                "Selected transition option has a visible border");
        }
        vm.SelectSceneTransitionCommand.Execute("Nenhuma");
        vm.SelectSceneTransitionDurationCommand.Execute("Rapida");
        SavePanel(transitions, 232, 192, Path.Combine(output, "transitions.png"));
        SavePanel(palette, 224, 120, Path.Combine(output, "annotation.png"));
    }

    private static void SavePanel(FrameworkElement panel, int width, int height, string path)
    {
        panel.Measure(new Size(width, height));
        panel.Arrange(new Rect(0, 0, width, height));
        panel.UpdateLayout();
        Save(panel, new Size(width, height), path);
    }

    private static void Save(Visual visual, Size size, string path)
    {
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T item) yield return item;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static BitmapSource SolidFrame(int width, int height, Color color)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B; pixels[i + 1] = color.G; pixels[i + 2] = color.R; pixels[i + 3] = 255;
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] Pixels(BitmapSource bitmap)
    {
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        return pixels;
    }

    private static void Tick(CaptureLoop loop) =>
        typeof(CaptureLoop).GetMethod("OnTick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(loop, new object?[] { null, EventArgs.Empty });

    private static bool CaptureBusy(CaptureLoop loop) =>
        (bool)typeof(CaptureLoop).GetField("_captureInProgress", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(loop)!;

    private static void Pump() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void PumpUntil(Func<bool> condition, string message)
    {
        var watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < 5000)
        {
            Pump();
            Thread.Sleep(5);
        }
        Check(condition(), message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }

    private sealed class TestSource : SourceBase
    {
        public TestSource(BitmapSource frame) => CurrentFrame = frame;
        public override Task<BitmapSource?> CaptureAsync() => Task.FromResult(CurrentFrame);
    }

    private sealed class DelayedSource : SourceBase
    {
        private readonly TaskCompletionSource<BitmapSource?> _frame = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Started;
        public override Task<BitmapSource?> CaptureAsync()
        {
            Started = true;
            return _frame.Task;
        }
        public void Complete(BitmapSource frame) => _frame.SetResult(frame);
    }
}
