using System.Windows.Media.Imaging;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Presentation;

/// <summary>
/// Handles presentation state (live, frozen, hidden).
/// Freeze captures the current frame and displays it while allowing
/// the presenter to continue working normally.
/// </summary>
public class PresentationRenderer
{
    private static PresentationRenderer? _instance;
    public static PresentationRenderer Instance => _instance ??= new PresentationRenderer();

    private PresentationState _state = PresentationState.Idle;
    public PresentationState State
    {
        get => _state;
        set
        {
            _state = value;
            StateChanged?.Invoke(this, _state);
        }
    }

    public event EventHandler<PresentationState>? StateChanged;

    private BitmapSource? _frozenFrame;
    public BitmapSource? FrozenFrame
    {
        get => _frozenFrame;
        set
        {
            _frozenFrame = value;
            FrozenFrameChanged?.Invoke(this, value);
        }
    }

    public event EventHandler<BitmapSource?>? FrozenFrameChanged;

    // Track previous state for proper resume
    private PresentationState _previousState = PresentationState.Idle;

    private PresentationRenderer() { }

    /// <summary>
    /// Transitions from Idle to Live state.
    /// </summary>
    public void SetLive()
    {
        if (State == PresentationState.Idle)
        {
            State = PresentationState.Live;
            LoggingService.Log("Presentation started (Idle -> Live)");
        }
    }

    /// <summary>
    /// Transitions back to Idle state (when presentation window is closed).
    /// </summary>
    public void SetIdle()
    {
        if (State != PresentationState.Idle)
        {
            _previousState = PresentationState.Idle;
            FrozenFrame = null;
            State = PresentationState.Idle;
            LoggingService.Log("Presentation stopped (-> Idle)");
        }
    }

    /// <summary>
    /// Freezes the presentation, capturing the current frame.
    /// </summary>
    public void Freeze(BitmapSource? currentFrame)
    {
        if (State == PresentationState.Frozen) return;

        _previousState = State;
        State = PresentationState.Frozen;
        FrozenFrame = currentFrame;
        LoggingService.Log("Presentation frozen");
    }

    /// <summary>
    /// Unfreezes and resumes presentation.
    /// Returns to Idle if the presentation was idle before freezing.
    /// </summary>
    public void Unfreeze()
    {
        if (State != PresentationState.Frozen) return;

        // Resume to the state before freezing. If previous was Idle, stay idle.
        // Otherwise, resume to Live so the user sees the presentation flowing.
        State = _previousState == PresentationState.Idle
            ? PresentationState.Idle
            : PresentationState.Live;

        FrozenFrame = null;
        LoggingService.Log("Presentation unfrozen");
    }

    /// <summary>
    /// Toggles freeze on/off.
    /// </summary>
    public void ToggleFreeze(BitmapSource? currentFrame)
    {
        if (State == PresentationState.Frozen)
            Unfreeze();
        else
            Freeze(currentFrame);
    }

    /// <summary>
    /// Hides the presentation with a black screen.
    /// </summary>
    public void Hide()
    {
        if (State == PresentationState.Hidden) return;

        if (State == PresentationState.Frozen)
            _previousState = PresentationState.Frozen;
        else
            _previousState = State;

        State = PresentationState.Hidden;
        LoggingService.Log("Presentation hidden");
    }

    /// <summary>
    /// Shows the presentation again.
    /// Returns to Idle if the presentation was idle before hiding.
    /// </summary>
    public void Show()
    {
        if (State != PresentationState.Hidden) return;

        // Resume to the state before hiding. If previous was Idle, stay idle.
        State = _previousState == PresentationState.Idle
            ? PresentationState.Idle
            : PresentationState.Live;

        LoggingService.Log("Presentation shown");
    }

    /// <summary>
    /// Gets the current frame based on presentation state.
    /// </summary>
    public BitmapSource? GetCurrentFrame(BitmapSource? liveFrame)
    {
        return State switch
        {
            PresentationState.Frozen => FrozenFrame ?? liveFrame,
            PresentationState.Hidden => null,
            _ => liveFrame
        };
    }
}
