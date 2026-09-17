using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace PresentationApp.Presentation;

/// <summary>
/// Holds the latest preview frame for the MainWindow preview pane.
/// INotifyPropertyChanged so MainWindow can bind to PreviewFrame.
/// </summary>
public class PreviewManager : INotifyPropertyChanged
{
    private static PreviewManager? _instance;
    public static PreviewManager Instance => _instance ??= new PreviewManager();

    private BitmapSource? _previewFrame;
    public BitmapSource? PreviewFrame
    {
        get => _previewFrame;
        private set
        {
            _previewFrame = value;
            OnPropertyChanged();
        }
    }

    private PreviewManager() { }

    public void SetFrame(BitmapSource? frame)
    {
        PreviewFrame = frame;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
