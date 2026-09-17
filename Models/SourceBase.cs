using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace PresentationApp.Models;

/// <summary>
/// Base class for all capture sources (windows, monitors, regions, images).
/// Each source can be captured and composited in the presentation.
/// </summary>
public abstract class SourceBase : INotifyPropertyChanged
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public SourceType Type { get; set; }
    public Rect Bounds { get; set; }
    private bool _isVisible = true;
    public bool IsVisible
    {
        get => _isVisible;
        set { _isVisible = value; OnPropertyChanged(); }
    }
    public int ZIndex { get; set; }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; OnPropertyChanged(); }
    }

    private Rect _layoutBounds = new Rect(0, 0, 1920, 1080);
    public Rect LayoutBounds
    {
        get => _layoutBounds;
        set { _layoutBounds = value; OnPropertyChanged(); }
    }

    private BitmapSource? _currentFrame;
    public BitmapSource? CurrentFrame
    {
        get => _currentFrame;
        set { _currentFrame = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// Captures the current state of this source.
    /// Returns null if capture fails.
    /// </summary>
    public abstract Task<BitmapSource?> CaptureAsync();

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
