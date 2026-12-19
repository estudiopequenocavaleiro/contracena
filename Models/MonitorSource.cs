using System.Runtime.InteropServices;
using System.Windows;
using PresentationApp.Capture;
namespace PresentationApp.Models;

/// <summary>Captures only the selected physical display, including visible popups.</summary>
public class MonitorSource : SourceBase
{
    public string DeviceName { get; set; } = string.Empty;
    public int MonitorIndex { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Rect LastCaptureBounds { get; private set; } = Rect.Empty;
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    public MonitorSource() { Type = SourceType.Monitor; }
    public override async Task<System.Windows.Media.Imaging.BitmapSource?> CaptureAsync()
    {
        return await Task.Run(() =>
        {
            var previous = MonitorCatalog.SetThreadDpiAwarenessContext(new IntPtr(-3));
            IntPtr handle = IntPtr.Zero;
            try
            {
                var monitor = MonitorCatalog.Resolve(DeviceName);
                if (monitor == null) { LastCaptureBounds = Rect.Empty; return null; }
                var bounds = monitor.Bounds;
                int width = (int)bounds.Width, height = (int)bounds.Height;
                using var bitmap = new System.Drawing.Bitmap(width, height);
                using var graphics = System.Drawing.Graphics.FromImage(bitmap);
                graphics.CopyFromScreen((int)bounds.X, (int)bounds.Y, 0, 0, new System.Drawing.Size(width, height));
                handle = bitmap.GetHbitmap();
                var frame = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero,
                    Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                frame.Freeze();
                LastCaptureBounds = bounds;
                return frame;
            }
            catch { LastCaptureBounds = Rect.Empty; return null; }
            finally
            {
                if (handle != IntPtr.Zero) DeleteObject(handle);
                if (previous != IntPtr.Zero) MonitorCatalog.SetThreadDpiAwarenessContext(previous);
            }
        });
    }
}
