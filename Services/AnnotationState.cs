using PresentationApp.Models;
using System.Windows.Media;

namespace PresentationApp.Services;

/// <summary>
/// Estado global das anotações.
/// </summary>
public static class AnnotationState
{
    private static bool _isEnabled;
    public static bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value) return;
            _isEnabled = value;
            IsEnabledChanged?.Invoke();
        }
    }

    /// <summary>
    /// Disparado quando IsEnabled muda. Usado para sincronizar a UI.
    /// </summary>
    public static event Action? IsEnabledChanged;

    public static AnnotationType CurrentTool { get; set; } = AnnotationType.Pen;
    public static InkLifetime CurrentLifetime { get; set; } = InkLifetime.Permanent;
    public static Color CurrentColor { get; set; } = Color.FromRgb(0xEF, 0x44, 0x44);
    public static double CurrentThickness { get; set; } = 3.0;
}
