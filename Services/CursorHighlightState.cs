using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using PresentationApp.Models;

namespace PresentationApp.Services;

/// <summary>
/// Local cursor sampling only while enabled. The halo is baked into each source frame,
/// so preview, source layout, zoom, transitions and freeze use the same coordinates.
/// No mouse input is intercepted or injected.
/// </summary>
public static class CursorHighlightState
{
    private sealed record Sample(Point Position, IntPtr Window, long ClickAt);
    private static Sample? _sample;
    private static DispatcherTimer? _timer;
    private static bool _enabled;
    private static bool _wasDown;
    private static long _clickAt;
    public static event Action? Changed;

    public static bool IsEnabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            if (value)
            {
                _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(16),
                    DispatcherPriority.Input, (_, _) => SampleCursor(), Application.Current.Dispatcher);
                _wasDown = (GetAsyncKeyState(1) & 0x8000) != 0;
                _clickAt = 0;
                SampleCursor();
                _timer.Start();
            }
            else
            {
                _timer?.Stop();
                Volatile.Write(ref _sample, null);
            }
            Changed?.Invoke();
        }
    }

    /// <summary>Resize only while Cursor is active and Shift is the sole modifier.</summary>
    public static bool ResizeWithWheel(int delta, ModifierKeys modifiers)
    {
        if (!IsEnabled || modifiers != ModifierKeys.Shift || delta == 0) return false;
        var settings = SettingsService.Current.General;
        double radius = Math.Clamp(settings.CursorRadius + Math.Sign(delta) * 2, 12, 64);
        if (radius != settings.CursorRadius)
        {
            settings.CursorRadius = radius;
            Changed?.Invoke();
        }
        return true;
    }

    private static void SampleCursor()
    {
        var previous = SetThreadDpiAwarenessContext(new IntPtr(-3));
        try
        {
            if (!GetCursorPos(out var point)) { Volatile.Write(ref _sample, null); return; }
            bool down = (GetAsyncKeyState(1) & 0x8000) != 0;
            if (down && !_wasDown) _clickAt = Environment.TickCount64;
            _wasDown = down;
            Volatile.Write(ref _sample, new Sample(new Point(point.X, point.Y),
                GetAncestor(WindowFromPoint(point), 2), _clickAt));
        }
        finally { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
    }

    /// <summary>Maps physical capture pixels, including negative monitor origins, to bitmap pixels.</summary>
    public static bool TryMap(Point cursor, Rect capture, int width, int height, out Point mapped)
    {
        mapped = default;
        if (capture.IsEmpty || capture.Width <= 0 || capture.Height <= 0 || width <= 0 || height <= 0
            || cursor.X < capture.Left || cursor.X >= capture.Right
            || cursor.Y < capture.Top || cursor.Y >= capture.Bottom) return false;
        mapped = new Point((cursor.X - capture.Left) * width / capture.Width,
            (cursor.Y - capture.Top) * height / capture.Height);
        return true;
    }

    public static BitmapSource Apply(SourceBase source, BitmapSource frame)
    {
        var sample = Volatile.Read(ref _sample);
        if (!IsEnabled || sample == null) return frame;
        Rect bounds;
        if (source is WindowSource window)
        {
            // Do not point through another app covering the captured window.
            if (sample.Window != GetAncestor(window.WindowHandle, 2) || IsIconic(window.WindowHandle)) return frame;
            if (DwmGetWindowAttribute(window.WindowHandle, 9, out var rect, Marshal.SizeOf<NativeRect>()) != 0)
                return frame;
            bounds = new Rect(rect.Left, rect.Top, Math.Max(0, rect.Right - rect.Left), Math.Max(0, rect.Bottom - rect.Top));
        }
        else if (source is MonitorSource)
        {
            // Match MonitorSource's existing virtual-desktop capture, not the monitor label.
            bounds = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        }
        else if (source is RegionSource region) bounds = region.Region;
        else return frame;

        if (!TryMap(sample.Position, bounds, frame.PixelWidth, frame.PixelHeight, out var center)) return frame;
        double scale = frame.PixelWidth / bounds.Width;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(frame, new Rect(0, 0, frame.PixelWidth, frame.PixelHeight));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, frame.PixelWidth, frame.PixelHeight)));
            var color = AnnotationState.CurrentColor;
            double radius = Math.Clamp(SettingsService.Current.General.CursorRadius, 12, 64) * scale;
            var fill = new SolidColorBrush(Color.FromArgb(65, color.R, color.G, color.B));
            var outline = new Pen(new SolidColorBrush(Color.FromArgb(220, color.R, color.G, color.B)), 2 * scale);
            if (SettingsService.Current.General.CursorShape == "Pointer")
            {
                var arrow = new StreamGeometry();
                using (var path = arrow.Open())
                {
                    path.BeginFigure(new Point(center.X - radius * .35, center.Y - radius * .55), true, true);
                    path.LineTo(new Point(center.X - radius * .35, center.Y + radius * .65), true, false);
                    path.LineTo(new Point(center.X - radius * .02, center.Y + radius * .35), true, false);
                    path.LineTo(new Point(center.X + radius * .25, center.Y + radius * .85), true, false);
                    path.LineTo(new Point(center.X + radius * .55, center.Y + radius * .69), true, false);
                    path.LineTo(new Point(center.X + radius * .25, center.Y + radius * .20), true, false);
                    path.LineTo(new Point(center.X + radius * .67, center.Y + radius * .15), true, false);
                }
                arrow.Freeze();
                dc.DrawGeometry(fill, outline, arrow);
            }
            else if (SettingsService.Current.General.CursorShape == "Square")
                dc.DrawRoundedRectangle(fill, outline, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2), 6 * scale, 6 * scale);
            else dc.DrawEllipse(SettingsService.Current.General.CursorShape == "Ring" ? null : fill, outline, center, radius, radius);
            double age = (Environment.TickCount64 - sample.ClickAt) / 450.0;
            if (sample.ClickAt != 0 && age >= 0 && age < 1)
            {
                var pulse = new Pen(new SolidColorBrush(Color.FromArgb((byte)(230 * (1 - age)), color.R, color.G, color.B)), 3 * scale);
                double pulseRadius = radius + 22 * age * scale;
                dc.DrawEllipse(null, pulse, center, pulseRadius, pulseRadius);
            }
            dc.Pop();
        }
        var result = new RenderTargetBitmap(frame.PixelWidth, frame.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeRect rect, int size);
}
