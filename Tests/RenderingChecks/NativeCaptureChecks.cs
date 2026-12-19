using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PresentationApp.Capture;

internal static class NativeCaptureChecks
{
    public static void RunAuxiliary(string output)
    {
        if (AuxiliaryWindowCapture.SupportsPopupClass("Photoshop", "Chrome_WidgetWin_0")
            || !AuxiliaryWindowCapture.SupportsPopupClass("Photoshop", "PSFloatC")
            || !AuxiliaryWindowCapture.SupportsPopupClass("Photoshop", "#32770"))
            throw new Exception("Photoshop internal surface filtering failed");
        var root = new Window { Title = "Auxiliary capture test", Width = 640, Height = 400,
            Left = 40, Top = 40, Background = Brushes.White, ShowActivated = false };
        var popup = new Window { Width = 200, Height = 120, Left = 140, Top = 140,
            WindowStyle = WindowStyle.None, Background = Brushes.Red, ShowActivated = false, ShowInTaskbar = false };
        var unrelated = new Window { Width = 100, Height = 100, Left = 400, Top = 140,
            WindowStyle = WindowStyle.None, Background = Brushes.Blue, ShowActivated = false };
        try
        {
            root.Show(); popup.Owner = root; popup.Show(); unrelated.Show(); Pump();
            var hwnd = new WindowInteropHelper(root).Handle;
            var pop = new WindowInteropHelper(popup).Handle;
            var other = new WindowInteropHelper(unrelated).Handle;
            var owned = AuxiliaryWindowCapture.GetOwnedWindows(hwnd);
            if (!owned.Contains(pop) || owned.Contains(other)) throw new Exception("Ownership filtering failed");
            var bounds = CaptureManager.GetCaptureBounds(hwnd);
            foreach (double scale in new[] { 1.0, .5, .25 })
            {
                var frame = AuxiliaryWindowCapture.Capture(hwnd, scale, out bool included)!;
                var plain = CaptureManager.Instance.CaptureWindow(hwnd, scale)!;
                if (!included || frame.PixelWidth != plain.PixelWidth || frame.PixelHeight != plain.PixelHeight)
                    throw new Exception("Popup changed source dimensions");
                Color At(int x, int y)
                {
                    var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                    var pixel = new byte[4];
                    converted.CopyPixels(new Int32Rect((int)((x - bounds.X) * frame.PixelWidth / bounds.Width),
                        (int)((y - bounds.Y) * frame.PixelHeight / bounds.Height), 1, 1), pixel, 4, 0);
                    return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
                }
                if (At(180, 180) != Colors.Red || At(440, 180) != Colors.White)
                    throw new Exception("Popup position or unrelated-window exclusion failed");
                Save(frame, Path.Combine(output, $"owned-popup-{scale}.png"));
            }
            popup.Hide(); Pump();
            AuxiliaryWindowCapture.Capture(hwnd, 1, out bool afterClose);
            if (afterClose) throw new Exception("Closed popup remained in capture");
            Console.WriteLine("PASS: owned popup capture, unrelated-window exclusion, stable framing at 3 qualities, and popup removal.");
        }
        finally { unrelated.Close(); popup.Close(); root.Close(); }
    }

    public static void ProbePhotoshop(string output)
    {
        var process = System.Diagnostics.Process.GetProcessesByName("Photoshop").FirstOrDefault();
        if (process == null) { Console.WriteLine("Photoshop is not running; live popup validation pending."); return; }
        var hwnd = process.MainWindowHandle;
        var owned = AuxiliaryWindowCapture.GetOwnedWindows(hwnd);
        foreach (var window in owned)
            Console.WriteLine($"Included class={AuxiliaryWindowCapture.GetWindowClass(window)} bounds={CaptureManager.GetCaptureBounds(window)}");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var combined = AuxiliaryWindowCapture.Capture(hwnd, 1, out bool included);
        timer.Stop();
        var plain = CaptureManager.Instance.CaptureWindow(hwnd);
        if (plain != null) Save(plain, Path.Combine(output, "photoshop-base.png"));
        if (combined != null) Save(combined, Path.Combine(output, "photoshop-combined.png"));
        Console.WriteLine($"Photoshop owned windows: {owned.Count}; included: {included}; size: {combined?.PixelWidth}x{combined?.PixelHeight}; capture: {timer.ElapsedMilliseconds} ms");
    }

    public static void Run(string output)
    {
        var source = new Window
        {
            Title = "Contracena capture regression test",
            Width = 640,
            Height = 400,
            Left = 40,
            Top = 40,
            Background = Brushes.White,
            ShowActivated = false,
            Content = new Border { Background = Brushes.White, BorderBrush = Brushes.Lime, BorderThickness = new Thickness(4) }
        };
        var destination = new Window
        {
            Title = "Contracena DWM regression test",
            Width = 640,
            Height = 400,
            Left = 720,
            Top = 40,
            Background = Brushes.Black,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false
        };
        try
        {
            source.Show();
            destination.Show();
            Pump();
            var src = new WindowInteropHelper(source).Handle;
            var dst = new WindowInteropHelper(destination).Handle;
            var result = PresentationApp.Capture.DwmThumbnail.DwmThumbnail.Register(dst, src, out var thumbnail);
            if (result != 0 || thumbnail == null) throw new InvalidOperationException($"DWM registration: {result}");
            using (thumbnail)
            {
                foreach (var mode in new[] { "normal", "maximized", "borderless" })
                {
                    source.WindowState = mode == "maximized" ? WindowState.Maximized : WindowState.Normal;
                    if (mode == "borderless")
                    {
                        source.WindowStyle = WindowStyle.None;
                        source.ResizeMode = ResizeMode.NoResize;
                    }
                    Pump();
                    GetWindowRect(src, out var bounds);
                    DwmGetWindowAttribute(src, 9, out var visible, Marshal.SizeOf<RECT>());
                    var dwmSize = thumbnail.GetSourceSize();
                    Console.WriteLine($"{mode}: Window={bounds}; visible={visible}; DWM={dwmSize}");
                    var dpiBefore = GetThreadDpiAwarenessContext();
                    var frame = CaptureManager.Instance.CaptureWindow(src)!;
                    if (frame == null || frame.PixelWidth != dwmSize.Width || frame.PixelHeight != dwmSize.Height)
                        throw new InvalidOperationException($"Capture and DWM disagree for {mode}");
                    if (!AreDpiAwarenessContextsEqual(dpiBefore, GetThreadDpiAwarenessContext()))
                        throw new InvalidOperationException("Capture changed the caller DPI context");
                    Save(frame, Path.Combine(output, $"native-{mode}.png"));
                    Console.WriteLine($"Captured={frame.PixelWidth}x{frame.PixelHeight}");
                    foreach (var quality in new[] { 0.25, 0.5, 0.75 })
                    {
                        var reduced = CaptureManager.Instance.CaptureWindow(src, quality);
                        if (reduced == null || Math.Abs(reduced.PixelWidth - dwmSize.Width * quality) > 1
                            || Math.Abs(reduced.PixelHeight - dwmSize.Height * quality) > 1)
                            throw new InvalidOperationException($"Capture quality changed framing: {mode}, {quality}");
                    }
                }
                Console.WriteLine("PASS: Native capture matches DWM in normal, maximized and borderless modes at all capture qualities.");
            }
        }
        finally
        {
            destination.Close();
            source.Close();
        }
    }

    private static void Save(BitmapSource frame, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(frame));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Pump()
    {
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Thread.Sleep(150);
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
        public override string ToString() => $"{Left},{Top},{Right},{Bottom} ({Right - Left}x{Bottom - Top})";
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT rect, int size);
    [DllImport("user32.dll")] private static extern IntPtr GetThreadDpiAwarenessContext();
    [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr first, IntPtr second);
}
