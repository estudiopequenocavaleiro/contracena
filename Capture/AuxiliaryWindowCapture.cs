using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PresentationApp.Capture;

/// <summary>Composes owned top-level windows inside the source's stable capture area.</summary>
public static class AuxiliaryWindowCapture
{
    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int capacity);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    public static bool IsOwnedBy(IntPtr candidate, IntPtr root)
    {
        if (candidate == IntPtr.Zero || candidate == root || root == IntPtr.Zero) return false;
        GetWindowThreadProcessId(root, out uint rootProcess);
        GetWindowThreadProcessId(candidate, out uint candidateProcess);
        if (rootProcess == 0 || rootProcess != candidateProcess) return false;
        // Follow ownership, not parent-child relationships; popups can own other popups.
        var owner = candidate;
        for (int depth = 0; depth < 32; depth++)
        {
            owner = GetWindow(owner, 4); // GW_OWNER
            if (owner == root) return true;
            if (owner == IntPtr.Zero || owner == candidate) return false;
        }
        return false;
    }

    private static bool IsCapturable(IntPtr window) => IsWindowVisible(window) && !IsIconic(window)
        && (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) != 0 || cloaked == 0);

    public static string GetWindowClass(IntPtr window)
    {
        var name = new System.Text.StringBuilder(256);
        return GetClassName(window, name, name.Capacity) > 0 ? name.ToString() : string.Empty;
    }

    public static bool SupportsPopupClass(string rootClass, string popupClass)
    {
        // Photoshop also owns invisible Chromium surfaces reported as WS_VISIBLE.
        // PrintWindow paints those as opaque black. Include its native floating
        // panels and Windows menus/dialogs; web-backed panels need another backend.
        return !string.Equals(rootClass, "Photoshop", StringComparison.OrdinalIgnoreCase)
            || popupClass is "PSFloatC" or "#32768" or "#32770";
    }

    public static IReadOnlyList<IntPtr> GetOwnedWindows(IntPtr root)
    {
        var windows = new List<IntPtr>();
        if (!IsCapturable(root)) return windows;
        string rootClass = GetWindowClass(root);
        EnumWindows((window, _) =>
        {
            if (IsOwnedBy(window, root) && IsCapturable(window)
                && SupportsPopupClass(rootClass, GetWindowClass(window))) windows.Add(window);
            return true;
        }, IntPtr.Zero);
        // EnumWindows is front-to-back. Paint the frontmost popup last.
        windows.Reverse();
        return windows;
    }

    public static BitmapSource? Capture(IntPtr root, double scale, out bool includesAuxiliaryWindows)
    {
        includesAuxiliaryWindows = false;
        var bounds = CaptureManager.GetCaptureBounds(root);
        var frame = CaptureManager.Instance.CaptureWindow(root, scale);
        if (frame == null || bounds.IsEmpty || CaptureManager.GetCaptureBounds(root) != bounds) return frame;
        var overlays = new List<(BitmapSource Frame, Rect Bounds)>();
        foreach (var window in GetOwnedWindows(root))
        {
            var popupBounds = CaptureManager.GetCaptureBounds(window);
            if (popupBounds.IsEmpty || !bounds.IntersectsWith(popupBounds)) continue;
            var popup = CaptureManager.Instance.CaptureWindow(window, scale);
            // A transient menu may close while PrintWindow is running. Never retain it for the next frame.
            if (popup != null && IsCapturable(window) && IsOwnedBy(window, root)
                && CaptureManager.GetCaptureBounds(window) == popupBounds)
                overlays.Add((popup, popupBounds));
        }
        if (overlays.Count == 0) return frame;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var output = new Rect(0, 0, frame.PixelWidth, frame.PixelHeight);
            dc.PushClip(new RectangleGeometry(output));
            dc.DrawImage(frame, output);
            foreach (var overlay in overlays)
            {
                double sx = frame.PixelWidth / bounds.Width, sy = frame.PixelHeight / bounds.Height;
                dc.DrawImage(overlay.Frame, new Rect((overlay.Bounds.Left - bounds.Left) * sx,
                    (overlay.Bounds.Top - bounds.Top) * sy, overlay.Bounds.Width * sx, overlay.Bounds.Height * sy));
            }
            dc.Pop();
        }
        var result = new RenderTargetBitmap(frame.PixelWidth, frame.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        includesAuxiliaryWindows = true;
        return result;
    }
}
