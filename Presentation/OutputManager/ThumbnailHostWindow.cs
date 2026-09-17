using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PresentationApp.Capture.DwmThumbnail;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Presentation;

/// <summary>
/// A second WPF Window that provides the opaque black background below the
/// transparent presentation overlay. It can still host DWM thumbnails, but the
/// current output path uses bitmap frames so monitors, regions, images,
/// spotlight, freeze and annotations share one rendering path.
/// </summary>
public class ThumbnailHostWindow
{
    private Window? _window;
    private Canvas? _thumbnailsCanvas;
    private bool _isFullscreen;

    public Window? Window => _window;
    public bool IsCreated => _window != null;
    public bool IsFullscreen => _isFullscreen;

    public void Create(int x, int y, int width, int height, bool fullscreen = true)
    {
        if (_window != null) return;

        _isFullscreen = fullscreen;

        _window = new Window
        {
            Title = "ContracenaThumbnails",
            WindowStyle = WindowStyle.None,
            Background = Brushes.Black,
            ShowInTaskbar = false,
            Topmost = false,
            ResizeMode = ResizeMode.NoResize,
            Left = x,
            Top = y,
            Width = width,
            Height = height,
            AllowsTransparency = false,
            Focusable = true,
            ShowActivated = false
        };

        // The output window should be clean because it is what gets shared.
        _thumbnailsCanvas = new Canvas
        {
            IsHitTestVisible = false,
            ClipToBounds = false
        };
        _window.Content = _thumbnailsCanvas;

        _window.Show();

        _window.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2)
            {
                OutputManager.Instance.ToggleFullscreen();
                e.Handled = true;
                return;
            }

            try
            {
                _window.DragMove();
                e.Handled = true;
            }
            catch
            {
                // DragMove can throw if the button state changes mid-drag.
            }
        };

        // ESC closes the presentation window from the host too
        _window.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                LoggingService.Log("ThumbnailHostWindow: ESC pressed");
                OutputManager.Instance.ClosePresentationWindow();
                e.Handled = true;
            }
        };

        LoggingService.Log($"ThumbnailHostWindow created at ({x},{y}) size {width}x{height}");
    }

    /// <summary>
    /// Add a thumbnail control for a source.
    /// </summary>
    public WindowThumbnailControl? AddThumbnail(IntPtr sourceHwnd)
    {
        if (_window == null || _thumbnailsCanvas == null || sourceHwnd == IntPtr.Zero)
            return null;

        var control = new WindowThumbnailControl { SourceHwnd = sourceHwnd };
        _thumbnailsCanvas.Children.Add(control);
        return control;
    }

    public void UpdateThumbnail(WindowThumbnailControl control, Rect destinationRect)
    {
        Canvas.SetLeft(control, destinationRect.Left);
        Canvas.SetTop(control, destinationRect.Top);
        control.Width = destinationRect.Width;
        control.Height = destinationRect.Height;
    }

    public void RemoveThumbnail(WindowThumbnailControl control)
    {
        _thumbnailsCanvas?.Children.Remove(control);
    }

    public void ShowAll()
    {
        if (_thumbnailsCanvas == null) return;
        foreach (var child in _thumbnailsCanvas.Children)
        {
            if (child is WindowThumbnailControl thumb) thumb.Show();
        }
    }

    public void HideAll()
    {
        if (_thumbnailsCanvas == null) return;
        foreach (var child in _thumbnailsCanvas.Children)
        {
            if (child is WindowThumbnailControl thumb) thumb.Hide();
        }
    }

    public void Resize(int x, int y, int width, int height)
    {
        if (_window != null)
        {
            _window.Left = x;
            _window.Top = y;
            _window.Width = width;
            _window.Height = height;
        }
    }

    public void Destroy()
    {
        if (_thumbnailsCanvas != null)
        {
            _thumbnailsCanvas.Children.Clear();
        }
        if (_window != null)
        {
            _window.Close();
            _window = null;
            LoggingService.Log("ThumbnailHostWindow destroyed");
        }
    }
}
