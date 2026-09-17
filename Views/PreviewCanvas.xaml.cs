using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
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

    /// <summary>
    /// Whether spotlight (zoom) mode is active.
    /// When active, scroll wheel zooms and middle mouse pans the zoom position.
    /// </summary>
    public bool IsSpotlightActive { get; set; }

    public PreviewCanvas()
    {
        InitializeComponent();
        Focusable = true;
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
            _lastPanPosition = e.GetPosition(SourcesItemsControl);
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
        if (!IsSpotlightActive) return;

        // Mouse position in canvas (1920x1080) coordinates
        var canvasMouse = GetCanvasPoint(e);
        double canvasMouseX = canvasMouse.X;
        double canvasMouseY = canvasMouse.Y;

        double oldZoom = SpotlightState.ZoomLevel;
        double newZoom = oldZoom;
        if (e.Delta > 0)
            newZoom += ZoomStep;
        else
            newZoom -= ZoomStep;
        newZoom = Math.Max(MinZoom, Math.Min(MaxZoom, newZoom));

        if (oldZoom > 1.0 && newZoom != oldZoom)
        {
            // When zooming, the visible point under the cursor should stay under the cursor.
            // Current center of the viewport in canvas coords:
            double viewportCenterX = (CanvasWidth / 2.0) + SpotlightState.PanX;
            double viewportCenterY = (CanvasHeight / 2.0) + SpotlightState.PanY;

            // Offset of cursor from current viewport center
            double offsetX = canvasMouseX - viewportCenterX;
            double offsetY = canvasMouseY - viewportCenterY;

            // We want the new viewport center to be such that the cursor stays in place.
            // scaleFactor = newZoom/oldZoom; the "zoom" pulls the cursor toward the center,
            // so we shift the center by offsetX * (1 - 1/scaleFactor).
            double scaleFactor = newZoom / oldZoom;
            viewportCenterX += offsetX * (1 - 1 / scaleFactor);
            viewportCenterY += offsetY * (1 - 1 / scaleFactor);

            SpotlightState.PanX = viewportCenterX - CanvasWidth / 2.0;
            SpotlightState.PanY = viewportCenterY - CanvasHeight / 2.0;

            // Clamp
            double maxPan = CanvasWidth * (newZoom - 1) / 2;
            SpotlightState.PanX = Math.Max(-maxPan, Math.Min(maxPan, SpotlightState.PanX));
            SpotlightState.PanY = Math.Max(-maxPan, Math.Min(maxPan, SpotlightState.PanY));
        }

        SpotlightState.ZoomLevel = newZoom;
        ApplyVisualZoom();

        LoggingService.Log($"Spotlight zoom: {newZoom:P0}, pan: ({SpotlightState.PanX:F0}, {SpotlightState.PanY:F0})");
        e.Handled = true;
    }

    private void ApplyVisualZoom()
    {
        if (SpotlightState.ZoomLevel <= 1.0)
        {
            SourcesItemsControl.RenderTransform = null;
            SourcesItemsControl.Clip = null;
            return;
        }

        // Compute the viewport rectangle in canvas coordinates (1920x1080).
        // SAME FORMULA as SceneCompositor.ApplySpotlightZoom:
        //   cropX = (W - W/zoom) / 2 - PanX
        double zoom = SpotlightState.ZoomLevel;
        double cropWidth = CanvasWidth / zoom;
        double cropHeight = CanvasHeight / zoom;
        double cropX = (CanvasWidth - cropWidth) / 2.0 - SpotlightState.PanX;
        double cropY = (CanvasHeight - cropHeight) / 2.0 - SpotlightState.PanY;

        // The ItemsControl displays the 1920x1080 canvas scaled to fit ActualWidth/ActualHeight.
        // Convert the crop rectangle (in canvas coords) into ItemsControl coords.
        double scaleToItems = Math.Min(
            SourcesItemsControl.ActualWidth / CanvasWidth,
            SourcesItemsControl.ActualHeight / CanvasHeight);
        double offsetX = (SourcesItemsControl.ActualWidth - CanvasWidth * scaleToItems) / 2;
        double offsetY = (SourcesItemsControl.ActualHeight - CanvasHeight * scaleToItems) / 2;

        double clipX = offsetX + cropX * scaleToItems;
        double clipY = offsetY + cropY * scaleToItems;
        double clipW = cropWidth * scaleToItems;
        double clipH = cropHeight * scaleToItems;

        // Render the whole canvas (no transform), and clip the ItemsControl to the viewport rect.
        SourcesItemsControl.RenderTransform = null;
        SourcesItemsControl.Clip = new RectangleGeometry(new Rect(clipX, clipY, clipW, clipH));
    }

    /// <summary>
    /// Reset zoom and pan to default state.
    /// </summary>
    public void ResetZoom()
    {
        SpotlightState.ZoomLevel = 1.0;
        SpotlightState.PanX = 0;
        SpotlightState.PanY = 0;
        SourcesItemsControl.RenderTransform = null;
        SourcesItemsControl.Clip = null;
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
            var currentPos = e.GetPosition(SourcesItemsControl);
            var delta = currentPos - _lastPanPosition;

            // Convert the pixel delta in screen space to canvas (1920x1080) coordinates.
            double scale = CanvasScale;
            if (scale <= 0) return;
            double canvasDeltaX = delta.X / scale;
            double canvasDeltaY = delta.Y / scale;

            // Inverted: dragging up should move the viewport UP (see content above current view).
            // Crop formula: cropX = (W - W/zoom) / 2 - PanX.
            //   To shift the viewport center RIGHT (positive viewportCenterX), PanX must INCREASE.
            //   To shift the viewport center DOWN, PanY must INCREASE.
            // So a natural drag-right means we WANT to see what's to the right,
            // which means we want to move the viewport center to the right,
            // which means PanX should DECREASE (cropX decreases = show content from further right).
            //
            // "Follow the drag": when user drags right, the viewport content should follow the drag
            // (the cursor "sticks" to a point in the content). That means the viewport center moves
            // in the OPPOSITE direction of the drag.
            SpotlightState.PanX -= canvasDeltaX;
            SpotlightState.PanY -= canvasDeltaY;

            // Clamp pan
            double maxPan = CanvasWidth * (SpotlightState.ZoomLevel - 1) / 2;
            SpotlightState.PanX = Math.Max(-maxPan, Math.Min(maxPan, SpotlightState.PanX));
            SpotlightState.PanY = Math.Max(-maxPan, Math.Min(maxPan, SpotlightState.PanY));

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
        // Tecla A ativa modo anotação
        if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            AnnotationState.IsEnabled = !AnnotationState.IsEnabled;
            AnnotationOverlay.IsAnnotationEnabled = AnnotationState.IsEnabled;
            AnnotationOverlay.Visibility = AnnotationState.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            if (AnnotationState.IsEnabled)
            {
                // Cancelar seleção de fonte ao ativar anotação
                if (DataContext is Scene currentScene)
                {
                    currentScene.SelectedSource = null;
                }
            }
            e.Handled = true;
            return;
        }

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
        if (scene.SelectedSource == source) return;
        if (scene.SelectedSource != null)
            scene.SelectedSource.IsSelected = false;
        scene.SelectedSource = source;
        source.IsSelected = true;
    }
}
