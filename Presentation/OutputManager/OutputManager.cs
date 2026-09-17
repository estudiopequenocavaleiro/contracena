using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using PresentationApp.Capture.DwmThumbnail;
using PresentationApp.Infrastructure.Logging;
using PresentationApp.Models;
using PresentationApp.Scenes;
using PresentationApp.Services;

namespace PresentationApp.Presentation;

/// <summary>
/// Manages the presentation output.
/// Uses DWM thumbnails for fast live window video, and falls back to a
/// composited bitmap whenever tools or non-window sources need pixel control.
/// </summary>
public class OutputManager
{
    private static OutputManager? _instance;
    public static OutputManager Instance => _instance ??= new OutputManager();

    private DwmPresentationWindow? _presentationWindow;
    private ThumbnailHostWindow? _thumbnailHost;
    private readonly Dictionary<SourceBase, WindowThumbnailControl> _thumbnailMap = new();
    private Scene? _currentScene;
    private System.Windows.Media.Imaging.BitmapSource? _lastFrame;
    private bool _isUsingDwmLive;
    private bool _syncingBounds;

    public Window? PresentationWindow => _presentationWindow;
    public bool IsFullscreen { get; private set; }
    public bool IsUsingDwmLive => _isUsingDwmLive;

    public event EventHandler? PresentationWindowClosed;

    private OutputManager()
    {
        PresentationRenderer.Instance.StateChanged += OnRendererStateChanged;
        SpotlightState.IsEnabledChanged += OnSpotlightChanged;
        SpotlightState.Changed += OnSpotlightChanged;
        SceneManager.Instance.ActiveSceneChanged += (s, e) =>
        {
            BindToActiveScene();
            UpdateVisualOutput();
        };
    }

    private void OnRendererStateChanged(object? sender, PresentationState state)
    {
        UpdateVisualOutput();
    }

    private void OnSpotlightChanged()
    {
        _presentationWindow?.ApplySpotlightZoom(SpotlightState.ZoomLevel, SpotlightState.PanX, SpotlightState.PanY);
        UpdateVisualOutput();
    }

    public void OpenPresentationWindow(bool fullscreen = true)
    {
        if (_presentationWindow != null)
        {
            _presentationWindow.Activate();
            return;
        }

        IsFullscreen = fullscreen;

        try
        {
            var workArea = SystemParameters.WorkArea;
            int x = fullscreen ? (int)workArea.Left : 100;
            int y = fullscreen ? (int)workArea.Top : 100;
            int width = fullscreen ? (int)workArea.Width : 1280;
            int height = fullscreen ? (int)workArea.Height : 720;

            _thumbnailHost = new ThumbnailHostWindow();
            _thumbnailHost.Create(x, y, width, height, fullscreen);
            if (_thumbnailHost.Window != null)
            {
                _thumbnailHost.Window.Topmost = fullscreen;
                _thumbnailHost.Window.LocationChanged += (s, e) => SyncOverlayBounds();
                _thumbnailHost.Window.SizeChanged += (s, e) =>
                {
                    SyncOverlayBounds();
                    UpdateAllThumbnails();
                };
            }

            _presentationWindow = new DwmPresentationWindow
            {
                WindowStyle = WindowStyle.None,
                Left = x,
                Top = y,
                Width = width,
                Height = height,
                Topmost = fullscreen,
                ShowActivated = false,
                Focusable = true
            };

            _presentationWindow.LocationChanged += (s, e) => SyncHostBounds();
            _presentationWindow.SizeChanged += (s, e) =>
            {
                SyncHostBounds();
                UpdateAllThumbnails();
            };

            _presentationWindow.Closed += (s, e) =>
            {
                UnbindFromCurrentScene();
                _presentationWindow = null;
                _thumbnailHost?.Destroy();
                _thumbnailHost = null;
                _isUsingDwmLive = false;
                PresentationWindowClosed?.Invoke(this, EventArgs.Empty);
                LoggingService.Log("Presentation window closed");
            };

            _presentationWindow.SourceInitialized += (s, e) =>
            {
                BindToActiveScene();
                UpdateVisualOutput();
            };

            _presentationWindow.Show();
            if (!fullscreen)
            {
                KeepControlWindowInFront();
            }

            LoggingService.Log($"Presentation opened (fullscreen={fullscreen})");
        }
        catch (Exception ex)
        {
            LoggingService.LogError("Failed to open presentation window", ex);
            _presentationWindow = null;
            _thumbnailHost?.Destroy();
            _thumbnailHost = null;
            throw;
        }
    }

    public void ClosePresentationWindow()
    {
        if (_presentationWindow != null)
        {
            _presentationWindow.Close();
            _presentationWindow = null;
            _thumbnailHost?.Destroy();
            _thumbnailHost = null;
            _isUsingDwmLive = false;
            LoggingService.Log("Presentation window closed by user");
        }
    }

    public void UpdatePresentationContent(System.Windows.Media.Imaging.BitmapSource? frame)
    {
        _lastFrame = frame;
        UpdateVisualOutput();
    }

    private void UpdateVisualOutput()
    {
        if (_presentationWindow == null) return;

        if (PresentationRenderer.Instance.State == PresentationState.Hidden)
        {
            _isUsingDwmLive = false;
            _thumbnailHost?.HideAll();
            _presentationWindow.SetBlackout(true);
            _presentationWindow.SetFrame(null);
            _presentationWindow.SetAnnotationOverlayVisible(false);
            return;
        }

        _presentationWindow.SetBlackout(false);

        if (ShouldUseDwmLive())
        {
            _isUsingDwmLive = true;
            _presentationWindow.SetFrame(null);
            _presentationWindow.SetAnnotationOverlayVisible(true);
            _thumbnailHost?.ShowAll();
            UpdateAllThumbnails();
            return;
        }

        _isUsingDwmLive = false;
        _thumbnailHost?.HideAll();
        _presentationWindow.SetAnnotationOverlayVisible(false);

        var frame = PresentationRenderer.Instance.State == PresentationState.Frozen
            ? _lastFrame ?? PresentationRenderer.Instance.FrozenFrame
            : _lastFrame;

        _presentationWindow.SetFrame(frame);
    }

    private bool ShouldUseDwmLive()
    {
        if (_presentationWindow == null || _thumbnailHost == null) return false;
        if (PresentationRenderer.Instance.State != PresentationState.Live) return false;
        if (SpotlightState.IsEnabled) return false;

        var scene = SceneManager.Instance.ActiveScene;
        if (scene == null) return false;

        var visibleSources = scene.Sources.Where(s => s.IsVisible).ToList();
        return visibleSources.Count > 0
            && visibleSources.All(s => s is WindowSource ws && ws.WindowHandle != IntPtr.Zero);
    }

    private void BindToActiveScene()
    {
        if (_presentationWindow == null || _thumbnailHost == null) return;

        var activeScene = SceneManager.Instance.ActiveScene;
        if (activeScene == null)
        {
            UnbindFromCurrentScene();
            return;
        }

        if (_currentScene == activeScene) return;

        UnbindFromCurrentScene();
        _currentScene = activeScene;
        SubscribeToScene(activeScene);

        foreach (var source in activeScene.Sources)
        {
            AddThumbnailForSource(source);
        }
    }

    private void UnbindFromCurrentScene()
    {
        if (_currentScene != null)
        {
            UnsubscribeFromScene(_currentScene);
            _currentScene = null;
        }

        foreach (var control in _thumbnailMap.Values.ToList())
        {
            _thumbnailHost?.RemoveThumbnail(control);
        }
        _thumbnailMap.Clear();
    }

    private void SubscribeToScene(Scene scene)
    {
        scene.PropertyChanged += OnScenePropertyChanged;
        scene.Sources.CollectionChanged += OnSourcesChanged;
        foreach (var source in scene.Sources)
        {
            source.PropertyChanged += OnSourcePropertyChanged;
        }
    }

    private void UnsubscribeFromScene(Scene scene)
    {
        scene.PropertyChanged -= OnScenePropertyChanged;
        scene.Sources.CollectionChanged -= OnSourcesChanged;
        foreach (var source in scene.Sources)
        {
            source.PropertyChanged -= OnSourcePropertyChanged;
        }
    }

    private void OnScenePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Scene.Layout))
        {
            UpdateAllThumbnails();
            UpdateVisualOutput();
        }
    }

    private void OnSourcesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (SourceBase source in e.NewItems)
            {
                source.PropertyChanged += OnSourcePropertyChanged;
                AddThumbnailForSource(source);
            }
        }

        if (e.OldItems != null)
        {
            foreach (SourceBase source in e.OldItems)
            {
                source.PropertyChanged -= OnSourcePropertyChanged;
                RemoveThumbnailForSource(source);
            }
        }

        UpdateVisualOutput();
    }

    private void OnSourcePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not SourceBase source) return;
        if (e.PropertyName == nameof(SourceBase.LayoutBounds)
            || e.PropertyName == nameof(SourceBase.IsVisible)
            || e.PropertyName == nameof(SourceBase.CurrentFrame))
        {
            UpdateThumbnail(source);
            UpdateVisualOutput();
        }
    }

    private void AddThumbnailForSource(SourceBase source)
    {
        if (_thumbnailHost == null) return;
        if (source is not WindowSource windowSource || windowSource.WindowHandle == IntPtr.Zero) return;

        var control = _thumbnailHost.AddThumbnail(windowSource.WindowHandle);
        if (control == null) return;

        _thumbnailMap[source] = control;
        UpdateThumbnail(source);
    }

    private void RemoveThumbnailForSource(SourceBase source)
    {
        if (!_thumbnailMap.TryGetValue(source, out var control)) return;
        _thumbnailHost?.RemoveThumbnail(control);
        _thumbnailMap.Remove(source);
    }

    private void UpdateAllThumbnails()
    {
        foreach (var source in _thumbnailMap.Keys.ToList())
        {
            UpdateThumbnail(source);
        }
    }

    private void UpdateThumbnail(SourceBase source)
    {
        if (!_thumbnailMap.TryGetValue(source, out var control)) return;
        if (_thumbnailHost?.Window == null) return;

        var winW = _thumbnailHost.Window.ActualWidth;
        var winH = _thumbnailHost.Window.ActualHeight;
        if (winW <= 0 || winH <= 0) return;

        const double canvasW = 1920.0;
        const double canvasH = 1080.0;
        double scale = Math.Min(winW / canvasW, winH / canvasH);
        double offsetX = (winW - canvasW * scale) / 2.0;
        double offsetY = (winH - canvasH * scale) / 2.0;

        var fitted = FitSourceInsideBounds(source, control);
        var dest = new Rect(
            offsetX + fitted.Left * scale,
            offsetY + fitted.Top * scale,
            fitted.Width * scale,
            fitted.Height * scale);

        _thumbnailHost.UpdateThumbnail(control, dest);
        if (source.IsVisible && ShouldUseDwmLive())
            control.Show();
        else
            control.Hide();
    }

    private static Rect FitSourceInsideBounds(SourceBase source, WindowThumbnailControl control)
    {
        var bounds = source.LayoutBounds;
        double sourceW = source.CurrentFrame?.PixelWidth ?? source.Bounds.Width;
        double sourceH = source.CurrentFrame?.PixelHeight ?? source.Bounds.Height;

        var dwmSize = control.GetSourceSize();
        if ((sourceW <= 0 || sourceH <= 0) && dwmSize.Width > 0 && dwmSize.Height > 0)
        {
            sourceW = dwmSize.Width;
            sourceH = dwmSize.Height;
        }

        if (sourceW <= 0 || sourceH <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            return bounds;

        double scale = Math.Min(bounds.Width / sourceW, bounds.Height / sourceH);
        double width = sourceW * scale;
        double height = sourceH * scale;

        return new Rect(
            bounds.X + (bounds.Width - width) / 2.0,
            bounds.Y + (bounds.Height - height) / 2.0,
            width,
            height);
    }

    private void SyncHostBounds()
    {
        if (_syncingBounds || _presentationWindow == null || _thumbnailHost == null) return;
        try
        {
            _syncingBounds = true;
            _thumbnailHost.Resize(
                (int)_presentationWindow.Left,
                (int)_presentationWindow.Top,
                (int)_presentationWindow.Width,
                (int)_presentationWindow.Height);
        }
        finally
        {
            _syncingBounds = false;
        }
    }

    private void SyncOverlayBounds()
    {
        if (_syncingBounds || _presentationWindow == null || _thumbnailHost?.Window == null) return;
        try
        {
            _syncingBounds = true;
            _presentationWindow.Left = _thumbnailHost.Window.Left;
            _presentationWindow.Top = _thumbnailHost.Window.Top;
            _presentationWindow.Width = _thumbnailHost.Window.Width;
            _presentationWindow.Height = _thumbnailHost.Window.Height;
        }
        finally
        {
            _syncingBounds = false;
        }
    }

    private static void KeepControlWindowInFront()
    {
        var mainWindow = Application.Current?.MainWindow;
        if (mainWindow == null) return;

        mainWindow.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (mainWindow.WindowState == WindowState.Minimized)
            {
                mainWindow.WindowState = WindowState.Normal;
            }

            mainWindow.Activate();
        }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    public void ToggleFullscreen()
    {
        if (_presentationWindow != null)
        {
            ClosePresentationWindow();
            OpenPresentationWindow(!IsFullscreen);
        }
    }
}
