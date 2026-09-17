using System.Runtime.InteropServices;
using System.Windows;

namespace PresentationApp.Models;

/// <summary>
/// Captures a specific application window.
/// </summary>
public class WindowSource : SourceBase
{
    public IntPtr WindowHandle { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public string WindowTitle { get; set; } = string.Empty;

    /// <summary>
    /// Escala de captura (1.0 = resolucao original, 0.5 = metade).
    /// Reduzir a resolucao melhora significativamente o fps.
    /// Default 1.0 mantem o comportamento original.
    /// </summary>
    public double CaptureScale { get; set; } = 1.0;

    public WindowSource()
    {
        Type = SourceType.Window;
    }

    public override async Task<System.Windows.Media.Imaging.BitmapSource?> CaptureAsync()
    {
        // Delegate to CaptureManager which uses PrintWindow API
        // (avoids feedback loop when PresentationApp window is on top)
        return await Task.Run(() =>
            PresentationApp.Capture.CaptureManager.Instance.CaptureWindow(WindowHandle, CaptureScale));
    }
}
