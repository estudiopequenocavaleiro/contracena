using System.Windows;
using System.Windows.Input;
using PresentationApp.Services;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Presentation;

/// <summary>
/// Presentation window that uses DWM Thumbnail API for high-performance
/// window mirroring (no bitmap capture).
///
/// Replaces the legacy WPF Window with ImageBrush.Background that captured
/// 30fps bitmaps via PrintWindow. Now the Windows compositor mirrors source
/// windows at native refresh rate with negligible CPU usage.
/// </summary>
public partial class DwmPresentationWindow : Window
{
    private bool _annotationOverlayAllowed;

    public DwmPresentationWindow()
    {
        InitializeComponent();

        // Trace lifecycle
        Loaded += (s, e) =>
        {
            LoggingService.Log($"DwmPresentationWindow.Loaded: ActualWidth={ActualWidth}, ActualHeight={ActualHeight}, AnnotationLayer.ActualWidth={AnnotationLayer.ActualWidth}, AnnotationLayer.ActualHeight={AnnotationLayer.ActualHeight}");
            RefreshAnnotations();
        };
        Closing += (s, e) => LoggingService.Log("DwmPresentationWindow.Closing");
        Closed += (s, e) => LoggingService.Log("DwmPresentationWindow.Closed");
        SizeChanged += (s, e) => RefreshAnnotations();

        AnnotationState.IsEnabledChanged += () =>
        {
            AnnotationLayer.IsAnnotationEnabled = false;
            AnnotationLayer.IsHitTestVisible = false;
            RefreshAnnotations();
        };

        AnnotationLayer.IsAnnotationEnabled = false;
        AnnotationLayer.IsHitTestVisible = false;
        AnnotationLayer.Visibility = Visibility.Collapsed;
        AnnotationManager.Instance.AnnotationsChanged += (s, e) => RefreshAnnotations();

        // Keyboard handler to close with ESC when the output window has focus.
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                LoggingService.Log("DwmPresentationWindow: ESC pressed, closing both windows");
                // Close the whole presentation (the OutputManager handles closing both)
                PresentationApp.Presentation.OutputManager.Instance.ClosePresentationWindow();
                e.Handled = true;
            }
        };

        MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2)
            {
                OutputManager.Instance.ToggleFullscreen();
                e.Handled = true;
                return;
            }

            if (WindowState == WindowState.Normal)
            {
                try
                {
                    DragMove();
                    e.Handled = true;
                }
                catch
                {
                    // DragMove can throw if the button state changes mid-drag.
                }
            }
        };
    }

    /// <summary>
    /// Apply spotlight zoom to the entire window content.
    /// </summary>
    public void ApplySpotlightZoom(double zoomLevel, double panX, double panY)
    {
        SpotlightTransform.Children.Clear();
    }

    /// <summary>
    /// Redraw annotations from the AnnotationManager state.
    /// </summary>
    public void RefreshAnnotations()
    {
        AnnotationLayer.RefreshAnnotations();
        if (!_annotationOverlayAllowed)
        {
            AnnotationLayer.Visibility = Visibility.Collapsed;
            return;
        }

        bool hasAnnotations = AnnotationManager.Instance.Annotations.Count > 0
            || AnnotationManager.Instance.CurrentAnnotation != null;
        AnnotationLayer.Visibility = hasAnnotations ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetFrame(System.Windows.Media.Imaging.BitmapSource? frame)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetFrame(frame));
            return;
        }

        FrameLayer.Source = frame;
        FrameLayer.Visibility = frame == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetBlackout(bool visible)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetBlackout(visible));
            return;
        }

        BlackoutLayer.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetAnnotationOverlayVisible(bool visible)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetAnnotationOverlayVisible(visible));
            return;
        }

        if (!visible)
        {
            _annotationOverlayAllowed = false;
            AnnotationLayer.Visibility = Visibility.Collapsed;
            return;
        }

        _annotationOverlayAllowed = true;
        RefreshAnnotations();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
    }
}
