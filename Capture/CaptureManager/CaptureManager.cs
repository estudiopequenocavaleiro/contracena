using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Capture;

/// <summary>
/// Information about a capturable window.
/// </summary>
public class WindowInfo
{
    public IntPtr Handle { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public int Left { get; set; }
    public int Top { get; set; }
    public int Right { get; set; }
    public int Bottom { get; set; }
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <summary>
/// Manages screen and window capture.
/// Uses GDI+ for bitmap capture.
/// </summary>
public class CaptureManager
{
    private static CaptureManager? _instance;
    public static CaptureManager Instance => _instance ??= new CaptureManager();

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr h);

    private const uint PW_CLIENTONLY = 0x00000001;
    private const uint PW_RENDERFULLCONTENT = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_APPWINDOW = 0x00040000;

    private const int DWMWA_CLOAKED = 14;
    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    private const uint GA_ROOT = 2;

    /// <summary>
    /// Checks if a window is cloaked by DWM (e.g., hidden UWP window handles).
    /// </summary>
    private bool IsWindowCloaked(IntPtr hWnd)
    {
        // Get the root window first (some child windows may not report cloak correctly)
        var rootWindow = GetAncestor(hWnd, GA_ROOT);
        if (DwmGetWindowAttribute(rootWindow, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0)
        {
            return cloaked != 0;
        }
        return false;
    }

    private CaptureManager() { }

    /// <summary>
    /// Gets all visible application windows that can be captured.
    /// </summary>
    public ObservableCollection<WindowInfo> GetAvailableWindows()
    {
        var windows = new ObservableCollection<WindowInfo>();

        // Windows shell/host/invisible wrapper processes to filter out
        var systemProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ApplicationFrameHost",
            "TextInputHost",
            "SystemSettings",
            "ShellExperienceHost",
            "SearchHost",
            "LockApp",
            "WinUIPC",
            "WindowsInternal",
            "SearchUI",
            "WerFault",
            "WerMgr",
            "dwm",
            "taskmgr",
            "LogonUI",
            "ScreenClippingHost",
            "SnippingTool",
            "explorer",
            "mstsc"
        };

        EnumWindows((hWnd, lParam) =>
        {
            try
            {
                if (!IsWindowVisible(hWnd)) return true;

                var exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);

                // Skip tool windows (no taskbar icon, not user-facing)
                if ((exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_APPWINDOW) == 0)
                    return true;

                // Skip cloaked windows — UWP apps create invisible handles via DWM
                if (IsWindowCloaked(hWnd)) return true;

                var length = GetWindowTextLength(hWnd);
                if (length == 0) return true;

                var sb = new System.Text.StringBuilder(length + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                var title = sb.ToString();

                if (string.IsNullOrWhiteSpace(title)) return true;
                if (title == "Program Manager") return true;

                GetWindowThreadProcessId(hWnd, out uint processId);
                var process = Process.GetProcessById((int)processId);
                var processName = process.ProcessName;

                // Skip Windows shell/host/invisible wrapper processes
                if (systemProcessNames.Contains(processName)) return true;

                GetWindowRect(hWnd, out var rect);

                var width = rect.Right - rect.Left;
                var height = rect.Bottom - rect.Top;

                // Skip tiny windows
                if (width < 50 || height < 50) return true;

                windows.Add(new WindowInfo
                {
                    Handle = hWnd,
                    Title = title,
                    ProcessName = processName,
                    Left = rect.Left,
                    Top = rect.Top,
                    Right = rect.Right,
                    Bottom = rect.Bottom
                });
            }
            catch { }

            return true;
        }, IntPtr.Zero);

        return windows;
    }

    /// <summary>
    /// Captures a specific window using PrintWindow API (captures content directly,
    /// not what's on screen at the window's position - works even if window is
    /// partially or fully covered by another window).
    /// </summary>
    /// <param name="hWnd">Handle da janela a capturar</param>
    /// <param name="scale">Escala de reducao (1.0 = original, 0.5 = metade).
    /// A janela e capturada no tamanho real e reduzida depois, preservando o
    /// enquadramento correto.</param>
    public System.Windows.Media.Imaging.BitmapSource? CaptureWindow(IntPtr hWnd, double scale = 1.0)
    {
        var previousDpiContext = IntPtr.Zero;
        try
        {
            if (hWnd == IntPtr.Zero)
            {
                LoggingService.LogWarning("CaptureWindow: hWnd is IntPtr.Zero");
                return null;
            }
            // DWM bounds are physical pixels. Use the same units for GetWindowRect
            // and PrintWindow, then restore the worker thread's previous context.
            previousDpiContext = SetThreadDpiAwarenessContext(new IntPtr(-3));
            if (!GetWindowRect(hWnd, out var rect))
            {
                LoggingService.LogWarning($"CaptureWindow: GetWindowRect failed for hWnd {hWnd}");
                return null;
            }

            var fullWidth = rect.Right - rect.Left;
            var fullHeight = rect.Bottom - rect.Top;
            if (fullWidth <= 0 || fullHeight <= 0)
            {
                LoggingService.LogWarning($"CaptureWindow: invalid dimensions {fullWidth}x{fullHeight} for hWnd {hWnd}");
                return null;
            }

            IntPtr windowDC = IntPtr.Zero;
            IntPtr compatibleDC = IntPtr.Zero;
            IntPtr compatibleBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            var captureRegion = GetVisibleCaptureRegion(hWnd, rect);

            try
            {
                windowDC = GetWindowDC(hWnd);
                if (windowDC == IntPtr.Zero)
                {
                    LoggingService.LogWarning($"CaptureWindow: GetWindowDC returned null for hWnd {hWnd}");
                    return null;
                }

                compatibleDC = CreateCompatibleDC(windowDC);
                compatibleBitmap = CreateCompatibleBitmap(windowDC, fullWidth, fullHeight);
                oldBitmap = SelectObject(compatibleDC, compatibleBitmap);

                // PW_RENDERFULLCONTENT (2) captures full window content including
                // DirectComposition, WPF/XAML, hardware-accelerated apps.
                bool success = PrintWindow(hWnd, compatibleDC, PW_RENDERFULLCONTENT);
                if (!success)
                {
                    LoggingService.LogWarning($"CaptureWindow: PrintWindow returned false for hWnd {hWnd} '{GetWindowTitle(hWnd)}'");
                    return null;
                }

                if (oldBitmap != IntPtr.Zero)
                {
                    SelectObject(compatibleDC, oldBitmap);
                    oldBitmap = IntPtr.Zero;
                }

                var bitmapSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    compatibleBitmap,
                    IntPtr.Zero,
                    captureRegion,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());

                if (scale < 0.999)
                {
                    var scaled = new System.Windows.Media.Imaging.TransformedBitmap(
                        bitmapSource,
                        new System.Windows.Media.ScaleTransform(scale, scale));
                    scaled.Freeze();
                    return scaled;
                }

                bitmapSource.Freeze();
                return bitmapSource;
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero && compatibleDC != IntPtr.Zero)
                    SelectObject(compatibleDC, oldBitmap);
                if (compatibleBitmap != IntPtr.Zero)
                    DeleteObject(compatibleBitmap);
                if (compatibleDC != IntPtr.Zero)
                    DeleteDC(compatibleDC);
                if (windowDC != IntPtr.Zero)
                    ReleaseDC(hWnd, windowDC);
            }
        }
        catch (Exception ex)
        {
            LoggingService.LogError($"CaptureWindow failed for hWnd {hWnd}", ex);
            return null;
        }
        finally
        {
            if (previousDpiContext != IntPtr.Zero)
                SetThreadDpiAwarenessContext(previousDpiContext);
        }
    }

    public static Rect GetCaptureBounds(IntPtr hWnd)
    {
        var previous = SetThreadDpiAwarenessContext(new IntPtr(-3));
        try
        {
            if (!GetWindowRect(hWnd, out var rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top) return Rect.Empty;
            var crop = GetVisibleCaptureRegion(hWnd, rect);
            return new Rect(rect.Left + crop.X, rect.Top + crop.Y, crop.Width, crop.Height);
        }
        finally { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
    }

    private static Int32Rect GetVisibleCaptureRegion(IntPtr hWnd, RECT windowRect)
    {
        int width = windowRect.Right - windowRect.Left;
        int height = windowRect.Bottom - windowRect.Top;
        var fullFrame = new Int32Rect(0, 0, width, height);
        if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT visible, Marshal.SizeOf<RECT>()) != 0)
            return fullFrame;

        // PrintWindow includes invisible resize borders; DWM thumbnails do not.
        // Crop only the OS-reported non-visible area, never the image's own black bars.
        int left = Math.Clamp(visible.Left - windowRect.Left, 0, width);
        int top = Math.Clamp(visible.Top - windowRect.Top, 0, height);
        int right = Math.Clamp(visible.Right - windowRect.Left, 0, width);
        int bottom = Math.Clamp(visible.Bottom - windowRect.Top, 0, height);
        return right > left && bottom > top
            ? new Int32Rect(left, top, right - left, bottom - top)
            : fullFrame;
    }

    private string GetWindowTitle(IntPtr hWnd)
    {
        try
        {
            var length = GetWindowTextLength(hWnd);
            if (length == 0) return string.Empty;
            var sb = new System.Text.StringBuilder(length + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Captures the entire virtual screen (all monitors).
    /// </summary>
    public System.Windows.Media.Imaging.BitmapSource? CaptureScreen()
    {
        try
        {
            var screenWidth = (int)SystemParameters.VirtualScreenWidth;
            var screenHeight = (int)SystemParameters.VirtualScreenHeight;
            var screenLeft = (int)SystemParameters.VirtualScreenLeft;
            var screenTop = (int)SystemParameters.VirtualScreenTop;

            using var bitmap = new System.Drawing.Bitmap(screenWidth, screenHeight);
            using var graphics = System.Drawing.Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(screenLeft, screenTop, 0, 0, new System.Drawing.Size(screenWidth, screenHeight));

            var bitmapSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                bitmap.GetHbitmap(),
                IntPtr.Zero,
                Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());

            bitmapSource.Freeze();
            return bitmapSource;
        }
        catch (Exception ex)
        {
            LoggingService.LogError("CaptureScreen failed", ex);
            return null;
        }
    }
}
