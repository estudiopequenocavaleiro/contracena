using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Capture.DwmThumbnail;

/// <summary>
/// A WPF FrameworkElement that hosts a DWM Thumbnail for a given source HWND.
///
/// The element itself is invisible (no visual rendering) — the DWM draws the
/// mirrored window content directly onto the parent window's surface at the
/// coordinates specified by <see cref="DestinationBounds"/>.
///
/// Bound to a Canvas via Canvas.Left/Top/Width/Height so the preview canvas
/// (where the user drags/resizes the source rectangle) drives the thumbnail
/// position in the presentation window in real time.
/// </summary>
public class WindowThumbnailControl : FrameworkElement
{
    private DwmThumbnail? _thumbnail;
    private IntPtr _parentHwnd;

    public static readonly DependencyProperty SourceHwndProperty =
        DependencyProperty.Register(nameof(SourceHwnd), typeof(IntPtr), typeof(WindowThumbnailControl),
            new PropertyMetadata(IntPtr.Zero, OnSourceHwndChanged));

    public IntPtr SourceHwnd
    {
        get => (IntPtr)GetValue(SourceHwndProperty);
        set => SetValue(SourceHwndProperty, value);
    }

    private static void OnSourceHwndChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WindowThumbnailControl control)
        {
            control.ReregisterThumbnail();
        }
    }

    public WindowThumbnailControl()
    {
        Visibility = Visibility.Hidden;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var helper = new WindowInteropHelper(Window.GetWindow(this));
        _parentHwnd = helper.Handle;
        ReregisterThumbnail();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DisposeThumbnail();
    }

    private void ReregisterThumbnail()
    {
        DisposeThumbnail();

        if (SourceHwnd == IntPtr.Zero || _parentHwnd == IntPtr.Zero) return;

        // Wait until layout has a non-zero size before registering
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ActualWidth > 0 && ActualHeight > 0)
                    ReregisterThumbnail();
            }), System.Windows.Threading.DispatcherPriority.Loaded);
            return;
        }

        int hr = DwmThumbnail.Register(_parentHwnd, SourceHwnd, out var thumb);
        if (hr != 0 || thumb == null)
        {
            LoggingService.LogWarning($"DwmRegisterThumbnail failed for {SourceHwnd}, hr=0x{hr:X8}");
            return;
        }

        _thumbnail = thumb;
        if (Dispatcher.CheckAccess())
            Visibility = Visibility.Visible;
        else
            Dispatcher.BeginInvoke(() => Visibility = Visibility.Visible);
        UpdateDestinationFromLayout();
    }

    public void UpdateDestinationFromLayout()
    {
        if (_thumbnail == null) return;

        var parentWindow = Window.GetWindow(this);
        if (parentWindow == null) return;

        // Translate from WPF element coordinates to parent window client coordinates
        var transform = TransformToAncestor(parentWindow);
        var topLeft = transform.Transform(new Point(0, 0));
        var bottomRight = transform.Transform(new Point(ActualWidth, ActualHeight));

        var dest = new Rect(topLeft.X, topLeft.Y,
            bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);

        _thumbnail.UpdateDestination(dest);
    }

    public Size GetSourceSize()
    {
        return _thumbnail?.GetSourceSize() ?? new Size(0, 0);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (_thumbnail != null && ActualWidth > 0 && ActualHeight > 0)
        {
            UpdateDestinationFromLayout();
        }
    }

    protected override void OnRender(System.Windows.Media.DrawingContext dc)
    {
        // No visual rendering — DWM draws the content.
    }

    private void DisposeThumbnail()
    {
        _thumbnail?.Dispose();
        _thumbnail = null;
    }

    public void UnregisterThumbnail()
    {
        DisposeThumbnail();
    }


    public void Show()
    {
        _thumbnail?.SetVisible(true);
        if (Dispatcher.CheckAccess())
            Visibility = Visibility.Visible;
        else
            Dispatcher.BeginInvoke(() => Visibility = Visibility.Visible);
    }

    public void Hide()
    {
        _thumbnail?.SetVisible(false);
        if (Dispatcher.CheckAccess())
            Visibility = Visibility.Hidden;
        else
            Dispatcher.BeginInvoke(() => Visibility = Visibility.Hidden);
    }
}

