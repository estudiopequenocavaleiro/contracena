using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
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
    private readonly Dictionary<SourceBase, WindowThumbnailControl> _thumbnailMap = new();
    private Scene? _currentScene;
    private System.Windows.Media.Imaging.BitmapSource? _lastFrame;
    private bool _isUsingDwmLive;
    private bool _forceCompositedFrameForTransition;
    private bool _isTogglingFullscreen;
    private Rect? _lastWindowedBounds;
    public Window? PresentationWindow => _presentationWindow;
    public bool IsFullscreen { get; private set; }
    public bool IsUsingDwmLive => _isUsingDwmLive;

    public event EventHandler? PresentationWindowClosed;

    private OutputManager()
    {
        PresentationRenderer.Instance.StateChanged += OnRendererStateChanged;
        SpotlightState.IsEnabledChanged += OnSpotlightChanged;
        SpotlightState.Changed += OnSpotlightChanged;
        AnnotationState.IsEnabledChanged += OnVisualToolsChanged;
        CursorHighlightState.Changed += OnVisualToolsChanged;
        AnnotationManager.Instance.AnnotationsChanged += (s, e) => OnVisualToolsChanged();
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

    private void OnVisualToolsChanged()
    {
        UpdateVisualOutput();
    }

    public void OpenPresentationWindow(bool fullscreen = true, Rect? preferredBounds = null)
    {
        if (_presentationWindow != null)
        {
            _presentationWindow.Activate();
            return;
        }

        IsFullscreen = fullscreen;

        try
        {
            var bounds = preferredBounds ?? (fullscreen
                ? GetPrimaryMonitorBounds()
                : _lastWindowedBounds ?? new Rect(100, 100, 960, 540));

            _presentationWindow = new DwmPresentationWindow
            {
                WindowStyle = WindowStyle.None,
                Left = bounds.Left,
                Top = bounds.Top,
                Width = bounds.Width,
                Height = bounds.Height,
                Topmost = fullscreen,
                ShowActivated = true,
                Focusable = true
            };
            _presentationWindow.LocationChanged += (s, e) => RememberWindowedBounds();
            _presentationWindow.SizeChanged += (s, e) =>
            {
                RememberWindowedBounds();
                UpdateAllThumbnails();
            };

            _presentationWindow.Closed += (s, e) =>
            {
                UnbindFromCurrentScene();
                _presentationWindow = null;
                _isUsingDwmLive = false;
                if (!_isTogglingFullscreen)
                {
                    PresentationWindowClosed?.Invoke(this, EventArgs.Empty);
                }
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

            LoggingService.Log($"Presentation opened (fullscreen={fullscreen}, bounds={bounds})");
        }
        catch (Exception ex)
        {
            LoggingService.LogError("Failed to open presentation window", ex);
            _presentationWindow = null;
            throw;
        }
    }

    public void ClosePresentationWindow()
    {
        if (_presentationWindow != null)
        {
            _presentationWindow.Close();
            _presentationWindow = null;
            _isUsingDwmLive = false;
            LoggingService.Log("Presentation window closed by user");
        }
    }

    public void UpdatePresentationContent(System.Windows.Media.Imaging.BitmapSource? frame)
    {
        _lastFrame = frame;
        UpdateVisualOutput();
    }
    public void SetSceneTransitionActive(bool isActive, bool refreshOutput = true)
    {
        if (_forceCompositedFrameForTransition == isActive) return;

        _forceCompositedFrameForTransition = isActive;
        if (refreshOutput)
        {
            UpdateVisualOutput();
        }
    }

    private void UpdateVisualOutput()
    {
        if (_presentationWindow == null) return;

        if (PresentationRenderer.Instance.State == PresentationState.Hidden)
        {
            RemoveAllThumbnailControls();
            _isUsingDwmLive = false;
            _presentationWindow.SetBlackout(true);
            _presentationWindow.SetFrame(null);
            _presentationWindow.SetAnnotationOverlayVisible(false);
            return;
        }

        _presentationWindow.SetBlackout(false);

        if (ShouldUseDwmLive())
        {
            if (!_isUsingDwmLive || _thumbnailMap.Count == 0)
            {
                RebuildThumbnailControls();
            }

            _isUsingDwmLive = true;
            _presentationWindow.SetFrame(null);
            _presentationWindow.SetAnnotationOverlayVisible(false);
            _presentationWindow.ShowAllThumbnails();
            UpdateAllThumbnails();
            return;
        }

        RemoveAllThumbnailControls();
        _isUsingDwmLive = false;
        _presentationWindow.SetAnnotationOverlayVisible(false);

        var frame = PresentationRenderer.Instance.State == PresentationState.Frozen
            ? _lastFrame ?? PresentationRenderer.Instance.FrozenFrame
            : _lastFrame;

        _presentationWindow.SetFrame(frame);
    }

    private bool ShouldUseDwmLive()
    {
        if (_presentationWindow == null) return false;
        if (PresentationRenderer.Instance.State != PresentationState.Live) return false;
        if (_forceCompositedFrameForTransition) return false;
        if (SpotlightState.IsEnabled) return false;

        if (HasActiveVisualOverlay()) return false;
        var scene = SceneManager.Instance.ActiveScene;
        if (scene == null) return false;

        var visibleSources = scene.Sources.Where(s => s.IsVisible).ToList();
        return visibleSources.Count > 0
            && visibleSources.All(s => s is WindowSource ws && ws.WindowHandle != IntPtr.Zero && !ws.HasCapturedAuxiliaryWindows);
    }

    private static bool HasActiveVisualOverlay()
    {
        return CursorHighlightState.IsEnabled || AnnotationState.IsEnabled
            || AnnotationManager.Instance.CurrentAnnotation != null
            || AnnotationManager.Instance.Annotations.Count > 0;
    }

    private void BindToActiveScene()
    {
        if (_presentationWindow == null) return;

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
    }

    private void UnbindFromCurrentScene()
    {
        if (_currentScene != null)
        {
            UnsubscribeFromScene(_currentScene);
            _currentScene = null;
        }

        RemoveAllThumbnailControls();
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
                if (_isUsingDwmLive)
                {
                    AddThumbnailForSource(source);
                }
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


    private void RebuildThumbnailControls()
    {
        RemoveAllThumbnailControls();
        if (_currentScene == null) return;

        foreach (var source in _currentScene.Sources)
        {
            AddThumbnailForSource(source);
        }
    }

    private void RemoveAllThumbnailControls()
    {
        foreach (var control in _thumbnailMap.Values.ToList())
        {
            _presentationWindow?.RemoveThumbnail(control);
        }

        _thumbnailMap.Clear();
    }

    private void AddThumbnailForSource(SourceBase source)
    {
        if (_presentationWindow == null) return;
        if (source is not WindowSource windowSource || windowSource.WindowHandle == IntPtr.Zero) return;

        var control = _presentationWindow.AddThumbnail(windowSource.WindowHandle);
        if (control == null) return;

        _thumbnailMap[source] = control;
        UpdateThumbnail(source);
    }

    private void RemoveThumbnailForSource(SourceBase source)
    {
        if (!_thumbnailMap.TryGetValue(source, out var control)) return;
        _presentationWindow?.RemoveThumbnail(control);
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
        if (_presentationWindow == null) return;

        var winW = _presentationWindow.ActualWidth;
        var winH = _presentationWindow.ActualHeight;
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

        _presentationWindow.UpdateThumbnail(control, dest);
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
        // The thumbnail uses visible window pixels, independent of bitmap quality.
        if (dwmSize.Width > 0 && dwmSize.Height > 0)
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
        if (_presentationWindow == null) return;

        bool nextFullscreen = !IsFullscreen;
        Rect nextBounds;

        if (nextFullscreen)
        {
            _lastWindowedBounds = new Rect(
                _presentationWindow.Left,
                _presentationWindow.Top,
                _presentationWindow.Width,
                _presentationWindow.Height);
            nextBounds = GetMonitorBoundsForWindow(_presentationWindow);
        }
        else
        {
            nextBounds = _lastWindowedBounds ?? new Rect(100, 100, 960, 540);
        }

        _isTogglingFullscreen = true;
        try
        {
            ClosePresentationWindow();
            OpenPresentationWindow(nextFullscreen, nextBounds);
        }
        finally
        {
            _isTogglingFullscreen = false;
        }
    }

    private void RememberWindowedBounds()
    {
        if (_presentationWindow == null || IsFullscreen) return;

        _lastWindowedBounds = new Rect(
            _presentationWindow.Left,
            _presentationWindow.Top,
            _presentationWindow.Width,
            _presentationWindow.Height);
    }

    private static Rect GetMonitorBoundsForRect(Rect bounds)
    {
        var center = new POINT
        {
            X = (int)(bounds.Left + bounds.Width / 2.0),
            Y = (int)(bounds.Top + bounds.Height / 2.0)
        };
        var monitor = MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST);
        return GetMonitorBounds(monitor, null);
    }
    private static Rect GetMonitorBoundsForWindow(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return GetPrimaryMonitorBounds();
        }

        var monitor = MonitorFromWindow(handle, MONITOR_DEFAULTTONEAREST);
        return GetMonitorBounds(monitor, window);
    }

    private static Rect GetPrimaryMonitorBounds()
    {
        var monitor = MonitorFromPoint(new POINT { X = 0, Y = 0 }, MONITOR_DEFAULTTOPRIMARY);
        return GetMonitorBounds(monitor, null);
    }

    private static Rect GetMonitorBounds(IntPtr monitor, Window? referenceWindow)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
        {
            return SystemParameters.WorkArea;
        }

        var topLeft = new Point(info.rcMonitor.Left, info.rcMonitor.Top);
        var bottomRight = new Point(info.rcMonitor.Right, info.rcMonitor.Bottom);

        var source = referenceWindow == null ? null : PresentationSource.FromVisual(referenceWindow);
        var transform = source?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
        topLeft = transform.Transform(topLeft);
        bottomRight = transform.Transform(bottomRight);

        return new Rect(topLeft, bottomRight);
    }

    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }
}

