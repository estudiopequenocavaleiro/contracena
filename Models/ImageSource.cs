using System.Windows.Media.Imaging;

namespace PresentationApp.Models;

/// <summary>
/// Loads and displays a static image as a source.
/// </summary>
public class ImageSource : SourceBase
{
    public string FilePath { get; set; } = string.Empty;
    private BitmapImage? _image;

    public ImageSource()
    {
        Type = SourceType.Image;
    }

    public void LoadImage()
    {
        try
        {
            _image = new BitmapImage();
            _image.BeginInit();
            _image.UriSource = new Uri(FilePath);
            _image.CacheOption = BitmapCacheOption.OnLoad;
            _image.EndInit();
            _image.Freeze();
        }
        catch
        {
            _image = null;
        }
    }

    public override async Task<BitmapSource?> CaptureAsync()
    {
        return await Task.Run(() =>
        {
            if (_image == null) LoadImage();
            return _image;
        });
    }
}
