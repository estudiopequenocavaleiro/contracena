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
