using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PresentationApp.Capture;
using PresentationApp.Models;
using PresentationApp.Presentation;
using PresentationApp.Scenes;
using PresentationApp.Services;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.ViewModels;

/// <summary>
/// Main window view model - controls the presentation.
/// </summary>
public class MainViewModel : INotifyPropertyChanged
{
    private readonly SceneManager _sceneManager;
    private readonly CaptureManager _captureManager;
    private readonly PresentationRenderer _renderer;
    private readonly OutputManager _outputManager;
    private BitmapSource? _lastPresentedFrame;
    private BitmapSource? _transitionStartFrame;
    private DateTime _transitionStartedAtUtc = DateTime.MinValue;
    private bool _isSceneTransitionActive;

    // Scenes
    public ObservableCollection<Scene> Scenes => _sceneManager.Scenes;

    private Scene? _selectedScene;
    public Scene? SelectedScene
    {
        get => _selectedScene;
        set
        {
            if (ReferenceEquals(_selectedScene, value)) return;

            var previousScene = _selectedScene;
            BeginSceneTransition(previousScene, value);

            _selectedScene = value;
            _sceneManager.ActiveScene = value;
            CaptureLoop.Instance.Scene = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentSourcesText));
            OnPropertyChanged(nameof(ShowPlaceholder));
        }
    }

    // Monitors
    public ObservableCollection<MonitorInfo> AvailableMonitors { get; } = new();

    private MonitorInfo? _selectedMonitor;
    public MonitorInfo? SelectedMonitor
    {
        get => _selectedMonitor;
        set { _selectedMonitor = value; OnPropertyChanged(); }
    }

    // Status
    public string CurrentSourcesText =>
        SelectedScene == null || !SelectedScene.Sources.Any()
            ? "Nenhuma fonte"
            : string.Join(" | ", SelectedScene.Sources.Select(s => s.Name));

    public bool ShowPlaceholder => SelectedScene == null || !SelectedScene.Sources.Any();

    // Presentation State
    public string PresentationStateText => _renderer.State switch
    {
        PresentationState.Live => "AO VIVO",
        PresentationState.Frozen => "CONGELADA",
        PresentationState.Hidden => "OCULTA",
        _ => ""
    };

    public Brush PresentationStateBackground => _renderer.State switch
    {
        PresentationState.Live => new SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 211, 153)),
        PresentationState.Frozen => new SolidColorBrush(System.Windows.Media.Color.FromRgb(96, 165, 250)),
        PresentationState.Hidden => new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 113, 113)),
        _ => Brushes.Transparent
    };

    // Status pill flags — used by header pills in the new layout
    public bool IsLiveActive => _renderer.State == PresentationState.Live;
    public bool IsFrozenActive => _renderer.State == PresentationState.Frozen;
    public bool IsHiddenActive => _renderer.State == PresentationState.Hidden;
    public bool IsIdleActive => !IsLiveActive && !IsFrozenActive && !IsHiddenActive;
    public bool IsCursorHighlightActive => CursorHighlightState.IsEnabled;
    public ICommand ToggleCursorHighlightCommand => new RelayCommand(() =>
    {
        CursorHighlightState.IsEnabled = !CursorHighlightState.IsEnabled;
        OnPropertyChanged(nameof(IsCursorHighlightActive));
    });

    public bool IsAnnotationActive => AnnotationState.IsEnabled;

    private string _selectedSceneTransition = "Fade";
    public string SelectedSceneTransition
    {
        get => _selectedSceneTransition;
        set
        {
            if (_selectedSceneTransition == value) return;
            _selectedSceneTransition = value;
            OnPropertyChanged();
            NotifySceneTransitionChanged();
        }
    }

    private string _selectedSceneTransitionDuration = "Media";
    public string SelectedSceneTransitionDuration
    {
        get => _selectedSceneTransitionDuration;
        set
        {
            if (_selectedSceneTransitionDuration == value) return;
            _selectedSceneTransitionDuration = value;
            OnPropertyChanged();
            NotifySceneTransitionDurationChanged();
        }
    }

    public bool IsSceneTransitionNoneActive => SelectedSceneTransition == "Nenhuma";
    public bool IsSceneTransitionCutActive => SelectedSceneTransition == "Corte";
    public bool IsSceneTransitionFadeActive => SelectedSceneTransition == "Fade";
    public bool IsSceneTransitionZoomActive => SelectedSceneTransition == "Zoom";
    public bool IsSceneTransitionSlideActive => SelectedSceneTransition == "Slide";
    public bool IsSceneTransitionFastActive => SelectedSceneTransitionDuration == "Rapida";
    public bool IsSceneTransitionMediumActive => SelectedSceneTransitionDuration == "Media";
    public bool IsSceneTransitionSlowActive => SelectedSceneTransitionDuration == "Lenta";

    private double SceneTransitionDurationMs => SelectedSceneTransitionDuration switch
    {
        "Rapida" => 300,
        "Lenta" => 900,
        _ => 600
    };

    // Single active status pill (header) — shows the current state with bigger text and more padding
    public string ActiveStatusText => _renderer.State switch
    {
        PresentationState.Live => "Ao vivo",
        PresentationState.Frozen => "Congelada",
        PresentationState.Hidden => "Oculta",
        _ => "Não iniciada"
    };

    public System.Windows.Media.Brush ActiveStatusBackground => _renderer.State switch
    {
        PresentationState.Live => new SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 211, 153)),    // success green
        PresentationState.Frozen => new SolidColorBrush(System.Windows.Media.Color.FromRgb(96, 165, 250)),   // info blue
        PresentationState.Hidden => new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 113, 113)),  // danger red
        _ => new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 25, 29))                              // surface dark
    };

    public System.Windows.Media.Brush ActiveStatusBorder => _renderer.State switch
    {
        PresentationState.Live => new SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 211, 153)),
        PresentationState.Frozen => new SolidColorBrush(System.Windows.Media.Color.FromRgb(96, 165, 250)),
        PresentationState.Hidden => new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 113, 113)),
        _ => new SolidColorBrush(System.Windows.Media.Color.FromRgb(38, 40, 47))   // border-subtle
    };

    public System.Windows.Media.Brush ActiveStatusDotColor => _renderer.State switch
    {
        PresentationState.Live => new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 255, 255)),   // white on green
        PresentationState.Frozen => new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 255, 255)),
        PresentationState.Hidden => new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 255, 255)),
        _ => new SolidColorBrush(System.Windows.Media.Color.FromRgb(155, 160, 168))   // text-secondary on dark
    };

    public System.Windows.Media.Brush ActiveStatusTextColor => _renderer.State switch
    {
        PresentationState.Live => new SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 15, 18)),       // dark text on green
        PresentationState.Frozen => new SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 15, 18)),
        PresentationState.Hidden => new SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 15, 18)),
        _ => new SolidColorBrush(System.Windows.Media.Color.FromRgb(232, 234, 237))   // primary text on dark
    };

    private bool _isSpotlightActive;
    public bool IsSpotlightActive
    {
        get => _isSpotlightActive;
        set { _isSpotlightActive = value; OnPropertyChanged(); }
    }

    // Annotation tool active flags — used by right panel icon buttons to highlight the selected tool
    public bool IsPenToolActive => AnnotationState.IsEnabled && AnnotationState.CurrentTool == AnnotationType.Pen;
    public bool IsArrowToolActive => AnnotationState.IsEnabled && AnnotationState.CurrentTool == AnnotationType.Arrow;
    public bool IsCircleToolActive => AnnotationState.IsEnabled && AnnotationState.CurrentTool == AnnotationType.Circle;
    public bool IsRectangleToolActive => AnnotationState.IsEnabled && AnnotationState.CurrentTool == AnnotationType.Rectangle;
    public bool IsRedColorActive => AnnotationState.CurrentColor == System.Windows.Media.Color.FromRgb(0xEF, 0x44, 0x44);
    public bool IsYellowColorActive => AnnotationState.CurrentColor == System.Windows.Media.Color.FromRgb(0xFA, 0xCC, 0x15);
    public bool IsGreenColorActive => AnnotationState.CurrentColor == System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E);
    public bool IsBlueColorActive => AnnotationState.CurrentColor == System.Windows.Media.Color.FromRgb(0x38, 0xBD, 0xF8);
    public bool IsPinkColorActive => AnnotationState.CurrentColor == System.Windows.Media.Color.FromRgb(0xEC, 0x48, 0x99);
    public bool IsWhiteColorActive => AnnotationState.CurrentColor == Colors.White;
    public bool IsPurpleColorActive => AnnotationState.CurrentColor == Color.FromRgb(0x8B, 0x5C, 0xF6);
    public bool IsRoyalBlueColorActive => AnnotationState.CurrentColor == Color.FromRgb(0x25, 0x63, 0xEB);
    public bool IsOrangeColorActive => AnnotationState.CurrentColor == Color.FromRgb(0xFB, 0x92, 0x3C);

    public string FreezeButtonText => _renderer.State == PresentationState.Frozen ? "Retomar" : "Congelar";
    public string HideButtonText => _renderer.State == PresentationState.Hidden ? "Mostrar" : "Ocultar";

    // Annotation options
    private double _annotationThickness = 8.0;
    public double AnnotationThickness
    {
        get => _annotationThickness;
        set
        {
            var clamped = Math.Max(1.0, Math.Min(14.0, value));
            if (Math.Abs(_annotationThickness - clamped) < 0.01) return;

            _annotationThickness = clamped;
            AnnotationState.CurrentThickness = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AnnotationThicknessText));
        }
    }

    public string AnnotationThicknessText => $"{_annotationThickness:0} px";

    public bool IsInk3SecondsActive => SelectedInkLifetime == "3 segundos";
    public bool IsInk5SecondsActive => SelectedInkLifetime == "5 segundos";
    public bool IsInk10SecondsActive => SelectedInkLifetime == "10 segundos";
    public bool IsInkPermanentActive => SelectedInkLifetime == "Permanente";

    public ObservableCollection<string> InkLifetimeOptions { get; } = new()
    {
        "3 segundos",
        "5 segundos",
        "10 segundos",
        "Permanente"
    };

    private string _selectedInkLifetime = "5 segundos";
    public string SelectedInkLifetime
    {
        get => _selectedInkLifetime;
        set
        {
            _selectedInkLifetime = value;
            // Sincronizar com AnnotationState para que as anotações usem o tempo correto
            UpdateAnnotationStateLifetime(value);
            OnPropertyChanged();
            NotifyInkLifetimeChanged();
        }
    }

    private void UpdateAnnotationStateLifetime(string value)
    {
        AnnotationState.CurrentLifetime = value switch
        {
            "3 segundos" => InkLifetime.Seconds3,
            "5 segundos" => InkLifetime.Seconds5,
            "10 segundos" => InkLifetime.Seconds10,
            "Permanente" => InkLifetime.Permanent,
            _ => InkLifetime.Permanent
        };
    }

    // Cursor focus
    private bool _cursorFocusEnabled;
    public bool CursorFocusEnabled
    {
        get => _cursorFocusEnabled;
        set { _cursorFocusEnabled = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// Escala de captura (1.0 = original, 0.5 = metade). Aplica-se a todas as fontes WindowSource ativas.
    /// Reduzir a escala melhora significativamente o fps de captura.
    /// </summary>
    private double _captureScale = 1.0;
    public double CaptureScale
    {
        get => _captureScale;
        set
        {
            _captureScale = value;
            ApplyCaptureScaleToAllSources(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(CaptureScalePercent));
            NotifyCaptureQualityChanged();
        }
    }

    public string CaptureScalePercent => $"{(int)(_captureScale * 100)}%";
    public bool IsCapture25Active => Math.Abs(CaptureScale - 0.25) < 0.01;
    public bool IsCapture50Active => Math.Abs(CaptureScale - 0.50) < 0.01;
    public bool IsCapture75Active => Math.Abs(CaptureScale - 0.75) < 0.01;
    public bool IsCapture100Active => Math.Abs(CaptureScale - 1.00) < 0.01;
    public bool IsCaptureStar1Active => CaptureScale >= 0.25;
    public bool IsCaptureStar2Active => CaptureScale >= 0.50;
    public bool IsCaptureStar3Active => CaptureScale >= 0.75;
    public bool IsCaptureStar4Active => CaptureScale >= 1.00;

    private void ApplyCaptureScaleToAllSources(double scale)
    {
        if (SelectedScene?.Sources == null) return;
        foreach (var source in SelectedScene.Sources.OfType<WindowSource>())
        {
            source.CaptureScale = scale;
        }
    }

    public MainViewModel()
    {
        _sceneManager = SceneManager.Instance;
        _captureManager = CaptureManager.Instance;
        _renderer = PresentationRenderer.Instance;
        _outputManager = OutputManager.Instance;

        // Definir o tempo default imediatamente para evitar primeiro desenho permanente
        UpdateAnnotationStateLifetime(_selectedInkLifetime);
        AnnotationState.CurrentThickness = _annotationThickness;

        // Subscribe to events
        _sceneManager.ActiveSceneChanged += (s, scene) => SelectedScene = scene;

        _renderer.StateChanged += (s, state) =>
        {
            OnPropertyChanged(nameof(PresentationStateText));
            OnPropertyChanged(nameof(PresentationStateBackground));
            OnPropertyChanged(nameof(FreezeButtonText));
            OnPropertyChanged(nameof(HideButtonText));
            OnPropertyChanged(nameof(IsLiveActive));
            OnPropertyChanged(nameof(IsFrozenActive));
            OnPropertyChanged(nameof(IsHiddenActive));
            OnPropertyChanged(nameof(IsIdleActive));
            OnPropertyChanged(nameof(ActiveStatusText));
            OnPropertyChanged(nameof(ActiveStatusBackground));
            OnPropertyChanged(nameof(ActiveStatusBorder));
            OnPropertyChanged(nameof(ActiveStatusDotColor));
            OnPropertyChanged(nameof(ActiveStatusTextColor));
        };

        // Forward CaptureLoop frames to the PreviewManager (center pane)
        CaptureLoop.Instance.FrameReady += (s, frame) =>
        {
            // Keep the control preview immediate; transitions are audience-facing only.
            var displayFrame = ApplySceneTransition(frame);
            Presentation.PreviewManager.Instance.SetFrame(frame);
            _outputManager.UpdatePresentationContent(_renderer.GetCurrentFrame(displayFrame));
        };

        // When presentation window is closed (by any means: X button, ESC, OpenPresentationWindowCommand),
        // transition renderer state back to Idle so the header status pill reflects reality.
        _outputManager.PresentationWindowClosed += (s, e) =>
        {
            NotifyPresentationButton();
            _renderer.SetIdle();
            OnPropertyChanged(nameof(PresentationStateText));
            OnPropertyChanged(nameof(PresentationStateBackground));
            OnPropertyChanged(nameof(FreezeButtonText));
            OnPropertyChanged(nameof(HideButtonText));
            OnPropertyChanged(nameof(IsLiveActive));
            OnPropertyChanged(nameof(IsFrozenActive));
            OnPropertyChanged(nameof(IsHiddenActive));
            OnPropertyChanged(nameof(IsIdleActive));
            OnPropertyChanged(nameof(ActiveStatusText));
            OnPropertyChanged(nameof(ActiveStatusBackground));
            OnPropertyChanged(nameof(ActiveStatusBorder));
            OnPropertyChanged(nameof(ActiveStatusDotColor));
            OnPropertyChanged(nameof(ActiveStatusTextColor));
        };

        // Initialize monitors
        LoadAvailableMonitors();

        // Select first scene
        if (Scenes.Any())
            SelectedScene = Scenes.First();
    }

    private void BeginSceneTransition(Scene? previousScene, Scene? nextScene)
    {
        if (previousScene == null || nextScene == null) return;
        if (ReferenceEquals(previousScene, nextScene)) return;
        if (!CaptureLoop.Instance.IsRunning) return;
        if (SelectedSceneTransition == "Nenhuma") return;
        if (_renderer.State == PresentationState.Hidden || _renderer.State == PresentationState.Frozen) return;
        if (_lastPresentedFrame == null) return;

        _transitionStartFrame = _lastPresentedFrame;
        _transitionStartedAtUtc = DateTime.MinValue;
        _isSceneTransitionActive = true;
        _outputManager.SetSceneTransitionActive(true, refreshOutput: false);
        LoggingService.Log($"Scene transition started: {previousScene.Name} -> {nextScene.Name}");
    }

    private BitmapSource? ApplySceneTransition(BitmapSource? frame)
    {
        if (frame == null) return null;

        BitmapSource displayFrame = frame;
        if (_isSceneTransitionActive && _transitionStartFrame != null)
        {
            if (_transitionStartedAtUtc == DateTime.MinValue)
            {
                _transitionStartedAtUtc = DateTime.UtcNow;
            }

            var elapsedMs = (DateTime.UtcNow - _transitionStartedAtUtc).TotalMilliseconds;
            var progress = Math.Clamp(elapsedMs / SceneTransitionDurationMs, 0.0, 1.0);

            if (progress >= 1.0)
            {
                _isSceneTransitionActive = false;
                _transitionStartFrame = null;
                _outputManager.SetSceneTransitionActive(false, refreshOutput: false);
            }
            else
            {
                displayFrame = SceneCompositor.Instance.RenderTransitionFrame(_transitionStartFrame, frame, progress, SelectedSceneTransition);
                _outputManager.SetSceneTransitionActive(true, refreshOutput: false);
            }
        }

        _lastPresentedFrame = displayFrame;
        return displayFrame;
    }
    private void LoadAvailableMonitors()
    {
        AvailableMonitors.Clear();
        AvailableMonitors.Add(new MonitorInfo { Name = "Janela (compartilhavel)", IsWindowed = true });
        AvailableMonitors.Add(new MonitorInfo { Name = "Tela Cheia", IsWindowed = false });
        SelectedMonitor = AvailableMonitors.FirstOrDefault();
    }

    // Commands
    public ICommand AddSceneCommand => new RelayCommand(AddScene);
    public ICommand AddSourceCommand => new RelayCommand(AddSource);
    public ICommand DeleteSceneCommand => new RelayCommand(DeleteScene, () => SelectedScene != null);
    public ICommand RemoveSourceCommand => new RelayCommand(RemoveSelectedSource, () => SelectedScene?.SelectedSource != null);
    public ICommand SelectSceneByIndexCommand => new RelayCommand<string>(SelectSceneByIndex);
    public bool IsPresentationRunning => _outputManager.PresentationWindow != null;
    public string PresentationButtonText => IsPresentationRunning ? "Encerrar transmissão" : "Iniciar transmissão";
    public ICommand TogglePresentationCommand => new RelayCommand(() =>
    {
        if (IsPresentationRunning) ClosePresentationWindow(); else OpenPresentationWindow();
        NotifyPresentationButton();
    });
    private void NotifyPresentationButton()
    {
        OnPropertyChanged(nameof(IsPresentationRunning));
        OnPropertyChanged(nameof(PresentationButtonText));
    }
    public ICommand OpenPresentationWindowCommand => new RelayCommand(OpenPresentationWindow);
    public ICommand ClosePresentationWindowCommand => new RelayCommand(ClosePresentationWindow);
    public ICommand ToggleFreezeCommand => new RelayCommand(async () => await ToggleFreeze());
    public ICommand ToggleSpotlightCommand => new RelayCommand(ToggleSpotlight);
    public ICommand ToggleAnnotationCommand => new RelayCommand(ToggleAnnotation);
    public ICommand SelectAnnotationToolCommand => new RelayCommand<string>(SelectAnnotationTool);
    public ICommand SelectAnnotationColorCommand => new RelayCommand<string>(SelectAnnotationColor);
    public ICommand SelectInkLifetimeCommand => new RelayCommand<string>(SelectInkLifetime);
    public ICommand SelectCaptureQualityCommand => new RelayCommand<string>(SelectCaptureQuality);
    public ICommand SelectSceneTransitionCommand => new RelayCommand<string>(SelectSceneTransition);
    public ICommand SelectSceneTransitionDurationCommand => new RelayCommand<string>(SelectSceneTransitionDuration);
    public ICommand EditSceneCommand => new RelayCommand<Scene>(EditScene);
    public ICommand ClearAnnotationsCommand => new RelayCommand(ClearAnnotations);
    public ICommand HidePresentationCommand => new RelayCommand(async () => await ToggleHidePresentation());
    public ICommand CancelToolCommand => new RelayCommand(async () => await CancelTool());

    private void AddScene()
    {
        var sceneName = $"Cena {Scenes.Count + 1}";
        var scene = _sceneManager.CreateScene(sceneName);

        var shouldKeepCurrentSceneActive =
            SelectedScene?.Sources.Any() == true &&
            (CaptureLoop.Instance.IsRunning || _renderer.State != PresentationState.Idle);

        if (shouldKeepCurrentSceneActive)
        {
            LoggingService.Log($"Scene created without switching active preview during capture: {scene.Name}");
            return;
        }

        SelectedScene = scene;
    }

    private void AddSource()
    {
        if (SelectedScene == null)
        {
            LoggingService.LogWarning("No scene selected to add source");
            return;
        }

        try
        {
            LoggingService.Log("Opening AddSourceDialog");
            var dialog = new Views.AddSourceDialog
            {
                Owner = Application.Current.MainWindow,
                Topmost = true
            };
            LoggingService.Log("AddSourceDialog created");
            dialog.Activate();
            var result = dialog.ShowDialog();
            LoggingService.Log($"AddSourceDialog closed with: {result}");
            if (result == true && dialog.Result != null)
            {
                _sceneManager.AddSourceToActiveScene(dialog.Result);
                LoggingService.Log($"Source added. Scene sources count: {SelectedScene?.Sources.Count}");

                // Start capture loop FIRST (before setting Scene so the timer fires with new scene)
                if (!CaptureLoop.Instance.IsRunning)
                {
                    CaptureLoop.Instance.Start();
                    LoggingService.Log("CaptureLoop started by AddSource");
                }

                // Set the scene (this triggers RecalculateLayoutBounds)
                CaptureLoop.Instance.Scene = SelectedScene;
                LoggingService.Log("CaptureLoop.Scene set");

                // Auto-pick layout based on new source count
                if (SelectedScene != null)
                {
                    SelectedScene.AutoSelectLayout();
                    LoggingService.Log($"Layout auto-selected: {SelectedScene.Layout}");
                }

                OnPropertyChanged(nameof(CurrentSourcesText));
                OnPropertyChanged(nameof(ShowPlaceholder));
            }
        }
        catch (Exception ex)
        {
            LoggingService.LogError("AddSource failed", ex);
            System.Windows.MessageBox.Show($"Erro: {ex.Message}\n{ex.StackTrace}", "Erro",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    private void DeleteScene()
    {
        if (SelectedScene != null)
        {
            _sceneManager.DeleteScene(SelectedScene);
        }
    }

    private void EditScene(Scene? scene)
    {
        if (scene == null) return;

        var dialog = new Views.SceneSettingsDialog(scene)
        {
            Owner = Application.Current.MainWindow
        };
        dialog.ShowDialog();
    }

    public void MoveScene(Scene scene, int newIndex)
    {
        if (!Scenes.Contains(scene)) return;

        var boundedIndex = Math.Max(0, Math.Min(Scenes.Count - 1, newIndex));
        _sceneManager.MoveScene(scene, boundedIndex);
        SelectedScene = scene;
    }

    private void RemoveSelectedSource()
    {
        if (SelectedScene?.SelectedSource == null) return;

        var sourceToRemove = SelectedScene.SelectedSource;
        SelectedScene.Sources.Remove(sourceToRemove);
        SelectedScene.SelectedSource = null;
        SelectedScene.AutoSelectLayout();

        // Notify that the source was removed so the UI re-evaluates CanExecute
        OnPropertyChanged(nameof(SelectedScene));

        LoggingService.Log($"Source removed: {sourceToRemove.Name}");
    }

    private void SelectSceneByIndex(string? indexStr)
    {
        if (int.TryParse(indexStr, out var index))
        {
            _sceneManager.SelectSceneByIndex(index);
        }
    }

    private void OpenPresentationWindow()
    {
        if (SelectedScene != null)
        {
            CaptureLoop.Instance.Scene = SelectedScene;
        }

        if (!CaptureLoop.Instance.IsRunning)
        {
            CaptureLoop.Instance.Start();
        }

        if (_renderer.State == PresentationState.Idle)
        {
            _renderer.SetLive();
        }
        var isWindowed = SelectedMonitor?.IsWindowed ?? true;
        _outputManager.OpenPresentationWindow(fullscreen: !isWindowed);
        NotifyPresentationButton();
    }

    private void ClosePresentationWindow()
    {
        _outputManager.ClosePresentationWindow();
        _renderer.SetIdle();
    }

    private async System.Threading.Tasks.Task ToggleFreeze()
    {
        // Always works (even without active presentation) so the user can preview/test the feature.
        // When the presentation window is closed, the state returns to Idle regardless.
        System.Windows.Media.Imaging.BitmapSource? sceneFrame = SelectedScene != null
            ? await SceneCompositor.Instance.RenderSceneAsync(SelectedScene, 1920, 1080, applySpotlight: false)
            : null;
        _renderer.ToggleFreeze(sceneFrame);
        _outputManager.UpdatePresentationContent(_renderer.GetCurrentFrame(sceneFrame));
    }

    private void ToggleAnnotation()
    {
        if (AnnotationState.IsEnabled)
        {
            // Saindo do modo anotação - limpar todas as anotações
            AnnotationManager.Instance.ClearAll();
        }

        AnnotationState.IsEnabled = !AnnotationState.IsEnabled;
        if (AnnotationState.IsEnabled)
        {
            AnnotationState.CurrentTool = AnnotationType.Pen;
        }

        OnPropertyChanged(nameof(IsAnnotationActive));
        OnPropertyChanged(nameof(IsPenToolActive));
        OnPropertyChanged(nameof(IsArrowToolActive));
        OnPropertyChanged(nameof(IsCircleToolActive));
        OnPropertyChanged(nameof(IsRectangleToolActive));
        LoggingService.Log($"Annotation mode: {(AnnotationState.IsEnabled ? "ON" : "OFF")}");
    }

    private void ToggleSpotlight()
    {
        IsSpotlightActive = !IsSpotlightActive;
        SpotlightState.IsEnabled = IsSpotlightActive;

        // Also toggle zoom mode on PreviewCanvas
        var mainWindow = Application.Current.MainWindow as Views.MainWindow;
        if (mainWindow?.PreviewCanvas != null)
        {
            mainWindow.PreviewCanvas.IsSpotlightActive = IsSpotlightActive;
            if (!IsSpotlightActive)
            {
                mainWindow.PreviewCanvas.ResetZoom();
            }
        }

        LoggingService.Log($"Spotlight toggled: {(IsSpotlightActive ? "ON" : "OFF")}");
    }

    private void ClearAnnotations()
    {
        AnnotationManager.Instance.ClearAll();
        LoggingService.Log("All annotations cleared by user");
    }

    private void SelectAnnotationTool(string? tool)
    {
        if (string.IsNullOrEmpty(tool)) return;

        AnnotationState.CurrentTool = tool.ToLower() switch
        {
            "pen" => AnnotationType.Pen,
            "arrow" => AnnotationType.Arrow,
            "circle" => AnnotationType.Circle,
            "rectangle" => AnnotationType.Rectangle,
            _ => AnnotationType.Pen
        };

        // Ativar modo de anotação automaticamente se ainda não estiver
        if (!AnnotationState.IsEnabled)
        {
            AnnotationState.IsEnabled = true;
        }

        OnPropertyChanged(nameof(IsAnnotationActive));
        OnPropertyChanged(nameof(IsPenToolActive));
        OnPropertyChanged(nameof(IsArrowToolActive));
        OnPropertyChanged(nameof(IsCircleToolActive));
        OnPropertyChanged(nameof(IsRectangleToolActive));

        LoggingService.Log($"Annotation tool selected: {AnnotationState.CurrentTool}");
    }

    private void SelectAnnotationColor(string? colorText)
    {
        if (string.IsNullOrWhiteSpace(colorText)) return;

        try
        {
            if (ColorConverter.ConvertFromString(colorText) is System.Windows.Media.Color color)
            {
                AnnotationState.CurrentColor = color;
                NotifyAnnotationColorChanged();
                LoggingService.Log($"Annotation color selected: {colorText}");
            }
        }
        catch (Exception ex)
        {
            LoggingService.LogWarning($"Invalid annotation color '{colorText}': {ex.Message}");
        }
    }

    private void SelectInkLifetime(string? lifetime)
    {
        if (string.IsNullOrWhiteSpace(lifetime)) return;

        SelectedInkLifetime = lifetime;
        LoggingService.Log($"Ink lifetime selected: {lifetime}");
    }

    private void SelectCaptureQuality(string? quality)
    {
        CaptureScale = quality switch
        {
            "25" => 0.25,
            "50" => 0.50,
            "75" => 0.75,
            "100" => 1.00,
            _ => CaptureScale
        };

        LoggingService.Log($"Capture quality selected: {CaptureScalePercent}");
    }

    private void SelectSceneTransition(string? transition)
    {
        if (string.IsNullOrWhiteSpace(transition)) return;
        SelectedSceneTransition = transition;
        LoggingService.Log($"Scene transition selected: {SelectedSceneTransition}");
    }

    private void SelectSceneTransitionDuration(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration)) return;
        SelectedSceneTransitionDuration = duration;
        LoggingService.Log($"Scene transition duration selected: {SelectedSceneTransitionDuration}");
    }

    private void NotifySceneTransitionChanged()
    {
        OnPropertyChanged(nameof(IsSceneTransitionNoneActive));
        OnPropertyChanged(nameof(IsSceneTransitionCutActive));
        OnPropertyChanged(nameof(IsSceneTransitionFadeActive));
        OnPropertyChanged(nameof(IsSceneTransitionZoomActive));
        OnPropertyChanged(nameof(IsSceneTransitionSlideActive));
    }

    private void NotifySceneTransitionDurationChanged()
    {
        OnPropertyChanged(nameof(IsSceneTransitionFastActive));
        OnPropertyChanged(nameof(IsSceneTransitionMediumActive));
        OnPropertyChanged(nameof(IsSceneTransitionSlowActive));
    }
    private void NotifyAnnotationColorChanged()
    {
        OnPropertyChanged(nameof(IsRedColorActive));
        OnPropertyChanged(nameof(IsYellowColorActive));
        OnPropertyChanged(nameof(IsGreenColorActive));
        OnPropertyChanged(nameof(IsBlueColorActive));
        OnPropertyChanged(nameof(IsPinkColorActive));
        OnPropertyChanged(nameof(IsWhiteColorActive));
        OnPropertyChanged(nameof(IsPurpleColorActive));
        OnPropertyChanged(nameof(IsRoyalBlueColorActive));
        OnPropertyChanged(nameof(IsOrangeColorActive));
    }

    private void NotifyInkLifetimeChanged()
    {
        OnPropertyChanged(nameof(IsInk3SecondsActive));
        OnPropertyChanged(nameof(IsInk5SecondsActive));
        OnPropertyChanged(nameof(IsInk10SecondsActive));
        OnPropertyChanged(nameof(IsInkPermanentActive));
    }

    private void NotifyCaptureQualityChanged()
    {
        OnPropertyChanged(nameof(IsCapture25Active));
        OnPropertyChanged(nameof(IsCapture50Active));
        OnPropertyChanged(nameof(IsCapture75Active));
        OnPropertyChanged(nameof(IsCapture100Active));
        OnPropertyChanged(nameof(IsCaptureStar1Active));
        OnPropertyChanged(nameof(IsCaptureStar2Active));
        OnPropertyChanged(nameof(IsCaptureStar3Active));
        OnPropertyChanged(nameof(IsCaptureStar4Active));
    }

    private async System.Threading.Tasks.Task ToggleHidePresentation()
    {
        // Always works (even without active presentation) so the user can preview/test the feature.
        // When the presentation window is closed, the state returns to Idle regardless.
        if (_renderer.State == PresentationState.Hidden)
        {
            _renderer.Show();
            // After showing, force a fresh frame from the composition
            System.Windows.Media.Imaging.BitmapSource? freshFrame = SelectedScene != null
                ? await SceneCompositor.Instance.RenderSceneAsync(SelectedScene, 1920, 1080)
                : null;
            _outputManager.UpdatePresentationContent(freshFrame);
        }
        else
        {
            _renderer.Hide();
            _outputManager.UpdatePresentationContent(null);
        }
    }

    private async System.Threading.Tasks.Task CancelTool()
    {
        if (_renderer.State == PresentationState.Frozen)
        {
            _renderer.Unfreeze();
            System.Windows.Media.Imaging.BitmapSource? freshFrame = SelectedScene != null
                ? await SceneCompositor.Instance.RenderSceneAsync(SelectedScene, 1920, 1080)
                : null;
            _outputManager.UpdatePresentationContent(freshFrame);
            return;
        }

        if (AnnotationState.IsEnabled)
        {
            AnnotationState.IsEnabled = false;
            AnnotationManager.Instance.ClearAll();
            OnPropertyChanged(nameof(IsAnnotationActive));
            OnPropertyChanged(nameof(IsPenToolActive));
            OnPropertyChanged(nameof(IsArrowToolActive));
            OnPropertyChanged(nameof(IsCircleToolActive));
            OnPropertyChanged(nameof(IsRectangleToolActive));
            return;
        }

        if (IsSpotlightActive)
        {
            ToggleSpotlight();
            return;
        }

        if (_outputManager.PresentationWindow != null || _renderer.State != PresentationState.Idle)
        {
            ClosePresentationWindow();
        }
    }

    private System.Windows.Media.Imaging.BitmapSource? CaptureCurrentScene()
    {
        // Kept for backwards compatibility but should not be used for freeze/hide.
        // Use SceneCompositor.Instance.RenderScene(SelectedScene, 1920, 1080) instead.
        return _captureManager.CaptureScreen();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// Monitor information for output selection.
/// </summary>
public class MonitorInfo
{
    public string Name { get; set; } = string.Empty;
    public bool IsWindowed { get; set; }
}

/// <summary>
/// Simple relay command implementation.
/// </summary>
public class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => _execute();
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }
}

/// <summary>
/// Generic relay command implementation.
/// </summary>
public class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke((T?)parameter) ?? true;
    public void Execute(object? parameter) => _execute((T?)parameter);
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }
}
