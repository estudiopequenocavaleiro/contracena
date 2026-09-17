namespace PresentationApp.Services;

/// <summary>
/// Estado global do Spotlight (zoom).
/// </summary>
public static class SpotlightState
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
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Disparado quando IsEnabled muda.
    /// </summary>
    public static event Action? IsEnabledChanged;
    public static event Action? Changed;

    /// <summary>
    /// Nível de zoom (1.0 = 100%, 2.0 = 200%, etc.)
    /// </summary>
    private static double _zoomLevel = 1.0;
    public static double ZoomLevel
    {
        get => _zoomLevel;
        set
        {
            if (Math.Abs(_zoomLevel - value) < 0.0001) return;
            _zoomLevel = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Deslocamento do pan em pixels (coordenadas relativas ao canvas 1920x1080).
    /// </summary>
    private static double _panX;
    public static double PanX
    {
        get => _panX;
        set
        {
            if (Math.Abs(_panX - value) < 0.0001) return;
            _panX = value;
            Changed?.Invoke();
        }
    }

    private static double _panY;
    public static double PanY
    {
        get => _panY;
        set
        {
            if (Math.Abs(_panY - value) < 0.0001) return;
            _panY = value;
            Changed?.Invoke();
        }
    }
}
