using System.Windows;

namespace PresentationApp.Models;

/// <summary>
/// Captures a specific region of the screen.
/// </summary>
public class RegionSource : SourceBase
{
    public Rect Region { get; set; }

    public RegionSource()
    {
        Type = SourceType.Region;
    }

    public override async Task<System.Windows.Media.Imaging.BitmapSource?> CaptureAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                var width = (int)Region.Width;
                var height = (int)Region.Height;

                if (width <= 0 || height <= 0) return null;

                using var bitmap = new System.Drawing.Bitmap(width, height);
                using var graphics = System.Drawing.Graphics.FromImage(bitmap);
                graphics.CopyFromScreen((int)Region.X, (int)Region.Y, 0, 0, new System.Drawing.Size(width, height));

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
