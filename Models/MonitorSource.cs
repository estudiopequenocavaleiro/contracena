using System.Windows;

namespace PresentationApp.Models;

/// <summary>
/// Captures an entire monitor/screen.
/// </summary>
public class MonitorSource : SourceBase
{
    public string DeviceName { get; set; } = string.Empty;
    public int MonitorIndex { get; set; }

    public MonitorSource()
    {
        Type = SourceType.Monitor;
    }

    public override async Task<System.Windows.Media.Imaging.BitmapSource?> CaptureAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                var screenWidth = (int)SystemParameters.VirtualScreenWidth;
                var screenHeight = (int)SystemParameters.VirtualScreenHeight;
                var screenLeft = (int)SystemParameters.VirtualScreenLeft;
                var screenTop = (int)SystemParameters.VirtualScreenTop;

                using var bitmap = new System.Drawing.Bitmap(screenWidth, screenHeight);
                using var graphics = System.Drawing.Graphics.FromImage(bitmap);
                graphics.CopyFromScreen(screenLeft, screenTop, 0, 0, new System.Drawing.Size(screenWidth, screenHeight));

                var bitmapSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    bitmap.GetHbitmap(),
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());

                bitmapSource.Freeze();
                return bitmapSource;
            }
            catch
            {
                return null;
            }
        });
    }
}
