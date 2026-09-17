using System.Runtime.InteropServices;
using System.Windows;

namespace PresentationApp.Capture.DwmThumbnail;

/// <summary>
/// P/Invoke wrapper for DWM Thumbnail API (dwmapi.dll).
///
/// DWM Thumbnail allows the Windows Desktop Window Manager to mirror a window's
/// contents onto another window without bitmap capture - the DWM already has
/// the window rendered in its composition, so it just redirects the surface.
///
/// This is the same API used by On Top Replica. It provides fluid motion
/// (DWM runs at native refresh rate, typically 60fps) with negligible CPU usage,
/// compared to PrintWindow/GDI capture which is pixel-by-pixel and CPU-bound.
/// </summary>
public sealed class DwmThumbnail : IDisposable
{
    private IntPtr _handle = IntPtr.Zero;
    private IntPtr _sourceHwnd;
    private bool _disposed;

    public IntPtr Handle => _handle;
    public IntPtr SourceHwnd => _sourceHwnd;
    public bool IsValid => _handle != IntPtr.Zero;

    [DllImport("dwmapi.dll")]
    private static extern int DwmRegisterThumbnail(
        IntPtr hwndDestination,
        IntPtr hwndSource,
        out IntPtr phThumbnailId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUnregisterThumbnail(IntPtr hThumbnailId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUpdateThumbnailProperties(
        IntPtr hThumbnailId,
        ref DWM_THUMBNAIL_PROPERTIES ptnProperties);

    [DllImport("dwmapi.dll")]
    private static extern int DwmQueryThumbnailSourceSize(
        IntPtr hThumbnail,
        out SIZE pSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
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
    private struct DWM_THUMBNAIL_PROPERTIES
    {
        public int dwFlags;
        public RECT rcDestination;
        public RECT rcSource;
        public byte opacity;
        public byte fVisible;
        public byte fSourceClientAreaOnly;
    }

    private const int DWM_TNP_RECTDESTINATION = 0x00000001;
    private const int DWM_TNP_RECTSOURCE = 0x00000002;
    private const int DWM_TNP_OPACITY = 0x00000004;
    private const int DWM_TNP_VISIBLE = 0x00000008;
    private const int DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;

    /// <summary>
    /// Register a DWM Thumbnail that mirrors <paramref name="sourceHwnd"/>
    /// onto the destination window <paramref name="destinationHwnd"/>.
    /// </summary>
    /// <returns>HRESULT (0 = success)</returns>
    public static int Register(IntPtr destinationHwnd, IntPtr sourceHwnd, out DwmThumbnail? thumbnail)
    {
        thumbnail = null;
        int hr = DwmRegisterThumbnail(destinationHwnd, sourceHwnd, out IntPtr handle);
        if (hr != 0 || handle == IntPtr.Zero)
            return hr;

        thumbnail = new DwmThumbnail(handle, sourceHwnd);
        return 0;
    }

    private DwmThumbnail(IntPtr handle, IntPtr sourceHwnd)
    {
        _handle = handle;
        _sourceHwnd = sourceHwnd;
    }

    /// <summary>
    /// Get the size of the source window in pixels (used to compute scaling).
    /// </summary>
    public Size GetSourceSize()
    {
        if (!IsValid) return new Size(0, 0);
        if (DwmQueryThumbnailSourceSize(_handle, out SIZE size) != 0)
            return new Size(0, 0);
        return new Size(size.cx, size.cy);
    }

    /// <summary>
    /// Update the destination rectangle (in destination window client coordinates).
    /// This is called whenever the user resizes/moves the source via the preview.
    /// </summary>
    public void UpdateDestination(Rect destination, bool visible = true, byte opacity = 255)
    {
        if (!IsValid || _disposed) return;

        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY | DWM_TNP_VISIBLE,
            rcDestination = new RECT
            {
                Left = (int)destination.Left,
                Top = (int)destination.Top,
                Right = (int)destination.Right,
                Bottom = (int)destination.Bottom
            },
            opacity = opacity,
            fVisible = (byte)(visible ? 1 : 0),
            fSourceClientAreaOnly = 0
        };

        int hr = DwmUpdateThumbnailProperties(_handle, ref props);
        if (hr != 0)
        {
            // Common case: window minimized or destroyed. Silently ignore.
        }
    }

    /// <summary>
    /// Show/hide the thumbnail without unregistering.
    /// </summary>
    public void SetVisible(bool visible)
    {
        if (!IsValid || _disposed) return;

        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_VISIBLE,
            fVisible = (byte)(visible ? 1 : 0)
        };
        DwmUpdateThumbnailProperties(_handle, ref props);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_handle != IntPtr.Zero)
        {
            DwmUnregisterThumbnail(_handle);
            _handle = IntPtr.Zero;
        }
    }
}
