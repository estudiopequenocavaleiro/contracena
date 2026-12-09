using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PresentationApp.Capture.DwmThumbnail;
using PresentationApp.Services;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Presentation;

/// <summary>
/// Presentation window that hosts the live DWM thumbnails, blackout layer,
/// bitmap fallback and annotations in a single capturable HWND.
/// </summary>
public partial class DwmPresentationWindow : Window
{
    private bool _annotationOverlayAllowed;

    public DwmPresentationWindow()
    {
        InitializeComponent();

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

        PreviewKeyDown += (s, e) =>
        {
            if (e.Key != Key.Escape && Application.Current.MainWindow is PresentationApp.Views.MainWindow control)
                control.HandleConfiguredShortcut(e);
            if (e.Key == Key.Escape)
            {
                LoggingService.Log("DwmPresentationWindow: ESC pressed, closing presentation");
                OutputManager.Instance.ClosePresentationWindow();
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

    public WindowThumbnailControl? AddThumbnail(IntPtr sourceHwnd)
    {
        if (sourceHwnd == IntPtr.Zero) return null;

        var control = new WindowThumbnailControl { SourceHwnd = sourceHwnd };
        ThumbnailLayer.Children.Add(control);
        return control;
    }

    public void UpdateThumbnail(WindowThumbnailControl control, Rect destinationRect)
    {
        Canvas.SetLeft(control, destinationRect.Left);
        Canvas.SetTop(control, destinationRect.Top);
        control.Width = destinationRect.Width;
        control.Height = destinationRect.Height;
        control.UpdateDestinationFromLayout();
    }

    public void RemoveThumbnail(WindowThumbnailControl control)
    {
        control.Hide();
        control.UnregisterThumbnail();
        ThumbnailLayer.Children.Remove(control);
    }

    public void ShowAllThumbnails()
    {
        ThumbnailLayer.Visibility = Visibility.Visible;
        foreach (var child in ThumbnailLayer.Children)
        {
            if (child is WindowThumbnailControl thumb) thumb.Show();
        }
    }

    public void HideAllThumbnails()
    {
        foreach (var child in ThumbnailLayer.Children)
        {
            if (child is WindowThumbnailControl thumb) thumb.Hide();
        }

        ThumbnailLayer.Visibility = Visibility.Collapsed;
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

