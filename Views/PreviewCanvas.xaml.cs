using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using PresentationApp.Models;
using PresentationApp.Services;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Views;

public partial class PreviewCanvas : UserControl
{
    private const double CanvasWidth = 1920.0;
    private const double CanvasHeight = 1080.0;
    private const double MinSize = 50.0;

    // Zoom controls
    private const double MinZoom = 1.0;
    private const double MaxZoom = 5.0;
    private const double ZoomStep = 0.1;
    private Point _lastPanPosition;
    private bool _isPanning;

    // Source dragging (left mouse)
    private bool _isDragging;
    private bool _isResizing;
    private Point _startMouse;
    private Rect _originalBounds;
    private string _resizeHandle = string.Empty;
    private SourceBase? _activeSource;
    private UIElement? _capturedElement;
    private DispatcherTimer? _cursorSizeBadgeTimer;

    /// <summary>
    /// Whether spotlight (zoom) mode is active.
    /// When active, scroll wheel zooms and middle mouse pans the zoom position.
    /// </summary>
    public bool IsSpotlightActive { get; set; }
    public bool IsSpotlightPreviewExpanded { get; private set; }
    public void ToggleSpotlightPreview()
    {
        IsSpotlightPreviewExpanded = !IsSpotlightPreviewExpanded;
        ApplyVisualZoom();
    }

    public PreviewCanvas()
    {
        InitializeComponent();
        Focusable = true;
        Loaded += (_, _) => { SpotlightState.Changed -= ApplyVisualZoom; SpotlightState.Changed += ApplyVisualZoom; ApplyVisualZoom(); };
        Unloaded += (_, _) => SpotlightState.Changed -= ApplyVisualZoom;
        SizeChanged += (_, _) => ApplyVisualZoom();
        PreviewKeyDown += OnPreviewKeyDown;

        // Inicializar AnnotationOverlay
        AnnotationOverlay.IsAnnotationEnabled = false;

        // Subscribe to scroll for zoom when spotlight is active
        PreviewMouseWheel += OnPreviewMouseWheel;

        // Handle mouse down for panning (middle button) vs source dragging (left button)
        MouseDown += OnPreviewMouseDown;
        MouseUp += OnPreviewMouseUp;

        // Sincronizar overlay quando AnnotationState muda (ex.: via botao Anotacao)
        AnnotationState.IsEnabledChanged += () =>
        {
            AnnotationOverlay.IsAnnotationEnabled = AnnotationState.IsEnabled;
            AnnotationOverlay.Visibility = AnnotationState.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        };

        // Assinar evento para atualizar anotações quando mudarem
        AnnotationManager.Instance.AnnotationsChanged += (s, e) => AnnotationOverlay.RefreshAnnotations();
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Middle mouse button = pan the zoom position (only in spotlight mode)
        if (e.MiddleButton == MouseButtonState.Pressed && IsSpotlightActive && SpotlightState.ZoomLevel > 1.0)
        {
            _isPanning = true;
            _lastPanPosition = e.GetPosition(RootGrid);
            CaptureMouse();
            e.Handled = true;
        }
        // Left button is handled by SourceBorder_MouseLeftButtonDown
    }

    private void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }

        if (_isDragging || _isResizing)
        {
            EndInteraction();
            e.Handled = true;
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (CursorHighlightState.ResizeWithWheel(e.Delta, Keyboard.Modifiers))
        {
            CursorSizeText.Text = $"Cursor: {SettingsService.Current.General.CursorRadius:0} px";
            CursorSizeBadge.Visibility = Visibility.Visible;
            _cursorSizeBadgeTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(1000), DispatcherPriority.Normal,
                (_, _) => { CursorSizeBadge.Visibility = Visibility.Collapsed; _cursorSizeBadgeTimer?.Stop(); }, Dispatcher);
            _cursorSizeBadgeTimer.Stop();
            _cursorSizeBadgeTimer.Start();
            e.Handled = true;
            return;
        }
        if (!IsSpotlightActive) return;

        var anchor = GetCanvasPoint(e);
        double oldZoom = SpotlightState.ZoomLevel;
        double newZoom = Math.Clamp(oldZoom + (e.Delta > 0 ? ZoomStep : -ZoomStep), MinZoom, MaxZoom);
        var pan = Helpers.SpotlightViewport.ZoomAt(anchor, oldZoom, newZoom, SpotlightState.PanX, SpotlightState.PanY);
        SpotlightState.ZoomLevel = newZoom;
        SpotlightState.PanX = pan.X;
        SpotlightState.PanY = pan.Y;
        ApplyVisualZoom();
        LoggingService.Log($"Spotlight zoom: {newZoom:P0}, pan: ({SpotlightState.PanX:F0}, {SpotlightState.PanY:F0})");
        e.Handled = true;
    }

    private void ApplyVisualZoom()
    {
        if (SourcesItemsControl == null || AnnotationOverlay == null) return;
        if (!SpotlightState.IsEnabled || SpotlightState.ZoomLevel <= 1)
        {
            SourcesItemsControl.RenderTransform = AnnotationOverlay.RenderTransform = Transform.Identity;
            SourcesItemsControl.Clip = AnnotationOverlay.Clip = null;
            return;
        }
        var crop = Helpers.SpotlightViewport.Crop(CanvasWidth, CanvasHeight, SpotlightState.ZoomLevel, SpotlightState.PanX, SpotlightState.PanY);
        double scale = CanvasScale;
        var clip = new RectangleGeometry(new Rect(CanvasOffsetX + crop.X * scale,
            CanvasOffsetY + crop.Y * scale, crop.Width * scale, crop.Height * scale));
        var transform = new MatrixTransform(Helpers.SpotlightViewport.PreviewTransform(
            new Size(SourcesItemsControl.ActualWidth, SourcesItemsControl.ActualHeight), crop, IsSpotlightPreviewExpanded));
        // Both layers share the transform. GetPosition on SourcesItemsControl/InkCanvas
        // automatically applies its inverse, preserving annotation and source coordinates.
        SourcesItemsControl.RenderTransform = transform;
        AnnotationOverlay.RenderTransform = transform;
        SourcesItemsControl.Clip = clip;
        AnnotationOverlay.Clip = clip;
    }

    public void ResetZoom()
    {
        SpotlightState.ZoomLevel = 1;
        SpotlightState.PanX = SpotlightState.PanY = 0;
        ApplyVisualZoom();
    }
    private double CanvasScale
    {
        get
        {
            if (SourcesItemsControl.ActualWidth <= 0 || SourcesItemsControl.ActualHeight <= 0)
                return 1;
            return Math.Min(SourcesItemsControl.ActualWidth / CanvasWidth,
                SourcesItemsControl.ActualHeight / CanvasHeight);
        }
    }

    private double CanvasOffsetX => (SourcesItemsControl.ActualWidth - CanvasWidth * CanvasScale) / 2.0;
    private double CanvasOffsetY => (SourcesItemsControl.ActualHeight - CanvasHeight * CanvasScale) / 2.0;

    private Point GetCanvasPoint(MouseEventArgs e)
    {
        var pos = e.GetPosition(SourcesItemsControl);
        double scale = CanvasScale;
        if (scale <= 0) return new Point(0, 0);

        return new Point(
            Math.Max(0, Math.Min(CanvasWidth, (pos.X - CanvasOffsetX) / scale)),
            Math.Max(0, Math.Min(CanvasHeight, (pos.Y - CanvasOffsetY) / scale)));
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        // Handle panning the zoom position with middle mouse
        if (_isPanning && IsSpotlightActive)
        {
            var currentPos = e.GetPosition(RootGrid);
            var delta = currentPos - _lastPanPosition;

            // Convert the pixel delta in screen space to canvas (1920x1080) coordinates.
            double scale = CanvasScale;
            if (scale <= 0) return;
            double canvasDeltaX = delta.X / scale;
            double canvasDeltaY = delta.Y / scale;

            double previewZoom = IsSpotlightPreviewExpanded ? SpotlightState.ZoomLevel : 1;
            var pan = Helpers.SpotlightViewport.ClampPan(new Point(
                SpotlightState.PanX - canvasDeltaX / previewZoom,
                SpotlightState.PanY - canvasDeltaY / previewZoom), SpotlightState.ZoomLevel);
            SpotlightState.PanX = pan.X;
            SpotlightState.PanY = pan.Y;
            _lastPanPosition = currentPos;
            ApplyVisualZoom();

            LoggingService.Log($"Spotlight pan: ({SpotlightState.PanX:F0}, {SpotlightState.PanY:F0})");
            return;
        }

        if (_activeSource == null) return;

        var pt = GetCanvasPoint(e);

        if (_isDragging)
        {
            double dx = pt.X - _startMouse.X;
            double dy = pt.Y - _startMouse.Y;

            double newX = _originalBounds.X + dx;
            double newY = _originalBounds.Y + dy;

            newX = Math.Max(0, Math.Min(CanvasWidth - _originalBounds.Width, newX));
            newY = Math.Max(0, Math.Min(CanvasHeight - _originalBounds.Height, newY));

            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                newX = Math.Round(newX / 10) * 10;
                newY = Math.Round(newY / 10) * 10;
            }

            _activeSource.LayoutBounds = new Rect(newX, newY, _originalBounds.Width, _originalBounds.Height);
        }
        else if (_isResizing)
        {
            double dx = pt.X - _startMouse.X;
            double dy = pt.Y - _startMouse.Y;

            double newX = _originalBounds.X;
            double newY = _originalBounds.Y;
            double newW = _originalBounds.Width;
            double newH = _originalBounds.Height;

            switch (_resizeHandle)
            {
                case "TopLeft":
                    newX = _originalBounds.X + dx;
                    newY = _originalBounds.Y + dy;
                    newW = _originalBounds.Width - dx;
                    newH = _originalBounds.Height - dy;
                    break;
                case "TopRight":
                    newY = _originalBounds.Y + dy;
                    newW = _originalBounds.Width + dx;
                    newH = _originalBounds.Height - dy;
                    break;
                case "BottomLeft":
                    newX = _originalBounds.X + dx;
                    newW = _originalBounds.Width - dx;
                    newH = _originalBounds.Height + dy;
                    break;
                case "BottomRight":
                    newW = _originalBounds.Width + dx;
                    newH = _originalBounds.Height + dy;
                    break;
            }

            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift
                && _originalBounds.Width > 0 && _originalBounds.Height > 0)
            {
                double aspect = _originalBounds.Width / _originalBounds.Height;
                newH = newW / aspect;
            }

            newW = Math.Max(MinSize, newW);
            newH = Math.Max(MinSize, newH);

            newX = Math.Max(0, Math.Min(CanvasWidth - newW, newX));
            newY = Math.Max(0, Math.Min(CanvasHeight - newH, newY));

            _activeSource.LayoutBounds = new Rect(newX, newY, newW, newH);
        }
    }

    private void EndInteraction()
    {
        if (_capturedElement != null)
        {
            Mouse.Capture(_capturedElement, CaptureMode.None);
            _capturedElement = null;
        }
        _isDragging = false;
        _isResizing = false;
        _activeSource = null;
        _resizeHandle = string.Empty;
    }

    private void SourceBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Don't start source drag if we're in spotlight mode panning
        if (_isPanning) return;

        if (sender is not FrameworkElement fe || fe.DataContext is not SourceBase source) return;
        if (DataContext is not Scene scene) return;

        SelectSource(scene, source);

        _startMouse = GetCanvasPoint(e);
        _isDragging = true;
        _activeSource = source;
        _originalBounds = source.LayoutBounds;

        // Capture mouse to receive move/up events even outside element
        Mouse.Capture(fe, CaptureMode.Element);
        _capturedElement = fe;

        Focus();
        e.Handled = true;
    }

    private void SourceBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging) EndInteraction();
    }

    private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Rectangle handle) return;
        if (handle.DataContext is not SourceBase source) return;
        if (DataContext is not Scene scene) return;

        SelectSource(scene, source);

        _startMouse = GetCanvasPoint(e);
        _isResizing = true;
        _activeSource = source;
        _resizeHandle = handle.Tag?.ToString() ?? string.Empty;
        _originalBounds = source.LayoutBounds;

        Mouse.Capture(handle, CaptureMode.Element);
        _capturedElement = handle;

        Focus();
        e.Handled = true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Escape desativa modo anotação e limpa anotações
        if (e.Key == Key.Escape && AnnotationState.IsEnabled)
        {
            AnnotationState.IsEnabled = false;
            AnnotationOverlay.IsAnnotationEnabled = false;
            AnnotationOverlay.Visibility = Visibility.Collapsed;
            AnnotationManager.Instance.ClearAll();
            e.Handled = true;
            return;
        }

        if (DataContext is not Scene scene || scene.SelectedSource == null) return;

        var source = scene.SelectedSource;
        const double Nudge = 10.0;
        const double FineNudge = 1.0;
        bool fine = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
        double amount = fine ? FineNudge : Nudge;

        double newX = source.LayoutBounds.X;
        double newY = source.LayoutBounds.Y;
        bool handled = true;

        switch (e.Key)
        {
            case Key.Left:
            case Key.A:
                if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
                {
                    newX -= amount;
                    break;
                }
                return;
            case Key.Right:
            case Key.D:
                newX += amount;
                break;
            case Key.Up:
            case Key.W:
                newY -= amount;
                break;
            case Key.Down:
            case Key.S:
                newY += amount;
                break;
            case Key.Delete:
            case Key.Back:
                scene.Sources.Remove(source);
                scene.AutoSelectLayout();
                scene.SelectedSource = null;
                e.Handled = true;
                return;
            case Key.Escape:
                scene.SelectedSource = null;
                e.Handled = true;
                return;
            default:
                handled = false;
                break;
        }

        if (handled)
        {
            newX = Math.Max(0, Math.Min(CanvasWidth - source.LayoutBounds.Width, newX));
            newY = Math.Max(0, Math.Min(CanvasHeight - source.LayoutBounds.Height, newY));
            source.LayoutBounds = new Rect(newX, newY, source.LayoutBounds.Width, source.LayoutBounds.Height);
            e.Handled = true;
        }
    }

    private static void SelectSource(Scene scene, SourceBase source)
    {
        scene.SelectedSource = source;
    }
}
