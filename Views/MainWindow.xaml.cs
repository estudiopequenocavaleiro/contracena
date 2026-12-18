using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MahApps.Metro.IconPacks;
using PresentationApp.Infrastructure.Logging;
using PresentationApp.Models;

namespace PresentationApp.Views;

/// <summary>
/// Main control window - visible only to the presenter.
/// </summary>
public partial class MainWindow : Window
{
    private Point _sceneDragStartPoint;
    private Scene? _draggedScene;
    private readonly DataTemplate _normalSceneItemTemplate;
    private readonly Style _normalSceneItemStyle;
    private bool? _scenePanelNarrow;
    private bool? _toolsPanelNarrow;

    public MainWindow()
    {
        InitializeComponent();
        var initialWidths = Services.SettingsService.Current.General;
        if (initialWidths.ScenePanelWidth > 170) _expandedSceneWidth = Math.Max(280, initialWidths.ScenePanelWidth);
        if (initialWidths.ToolsPanelWidth > 170) _expandedToolsWidth = initialWidths.ToolsPanelWidth;
        _normalSceneItemTemplate = ScenesListBox.ItemTemplate;
        _normalSceneItemStyle = ScenesListBox.ItemContainerStyle;
        // Share the same disappearing scrollbar with scene lists and tools.
        var scrollStyle = ToolsScroll.Resources[typeof(ScrollBar)];
        ScenePanelScroll.Resources[typeof(ScrollBar)] = scrollStyle;
        ScenesListBox.Resources[typeof(ScrollBar)] = scrollStyle;
        CompactPanelScroll.Resources[typeof(ScrollBar)] = scrollStyle;
        CompactScenesList.Resources[typeof(ScrollBar)] = scrollStyle;
        PreviewKeyDown += PresentationMode_PreviewKeyDown;
        PreviewMouseDown += ClearSourceSelectionOnOutsideClick;
        Loaded += (_, _) =>
        {
            ApplyLayoutPreset();
            UpdateScenePanelLayout(NormalScenesPanel.ActualWidth);
            UpdateToolsPanelLayout(NormalToolsPanel.ActualWidth);
            Services.AppearanceService.ApplyIcons(this);
        };
        SizeChanged += (_, _) => { if (!IsPresentationMode) ApplyPanelWidths(); };

        // Trace window lifecycle to help diagnose unexpected closes
        Loaded += (s, e) => LoggingService.Log($"MainWindow.Loaded (Title='{Title}')");
        Closing += (s, e) => LoggingService.Log("MainWindow.Closing");
        Closed += (s, e) =>
        {
            Presentation.CaptureLoop.Instance.Stop();
            Presentation.CaptureLoop.Instance.Scene = null;
            Services.CursorHighlightState.IsEnabled = false;
            Presentation.OutputManager.Instance.ClosePresentationWindow();
            LoggingService.Log("MainWindow.Closed: capture and output stopped");
        };
        Activated += (s, e) => LoggingService.Log($"MainWindow.Activated");
        Deactivated += (s, e) => LoggingService.Log("MainWindow.Deactivated");
    }

    private void ClearSourceSelectionOnOutsideClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (DataContext is not ViewModels.MainViewModel vm || vm.SelectedScene?.SelectedSource == null) return;
        var current = e.OriginalSource as DependencyObject;
        while (current != null)
        {
            // Keep resize handles, source dragging and source actions (e.g. Remove) usable.
            if (ReferenceEquals(current, SourcePropertiesPanel)) return;
            if (current is FrameworkElement element && element.DataContext is SourceBase) return;
            current = current is System.Windows.Media.Visual || current is System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        vm.SelectedScene.SelectedSource = null;
        // Do not consume the click: the clicked tool or scene must still respond.
    }
    public bool IsPresentationMode { get; private set; }
    private Rect _controlRestoreBounds;
    private WindowState _controlRestoreState;
    private WindowStyle _controlRestoreStyle;
    private ResizeMode _controlRestoreResize;
    private double _controlRestoreMinWidth;
    private bool _presentationHalfScreen;
    private bool _presentationHalfScreenOnRight;
    private double _expandedSceneWidth = 280;
    private double _expandedToolsWidth = 280;

    private void NormalScenesPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        => UpdateScenePanelLayout(e.NewSize.Width);

    private void UpdateScenePanelLayout(double width)
    {
        if (SceneActionsGrid == null || _normalSceneItemTemplate == null) return;
        bool narrow = width < 210;
        if (_scenePanelNarrow == narrow) return;
        _scenePanelNarrow = narrow;
        SceneTransitionControls.ArrangeButtons(SceneActionsGrid, narrow ? 2 : 3, narrow ? 2 : 3);
        CreateSceneLabel.Visibility = AddSourceLabel.Visibility = DeleteSceneLabel.Visibility =
            narrow ? Visibility.Collapsed : Visibility.Visible;
        var template = narrow ? (DataTemplate)ScenesListBox.Resources["CompactSceneTemplate"] : _normalSceneItemTemplate;
        if (!ReferenceEquals(ScenesListBox.ItemTemplate, template)) ScenesListBox.ItemTemplate = template;
        var style = narrow ? (Style)ScenesListBox.Resources["CompactSceneItemStyle"] : _normalSceneItemStyle;
        if (!ReferenceEquals(ScenesListBox.ItemContainerStyle, style)) ScenesListBox.ItemContainerStyle = style;
    }

    private void NormalToolsPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        => UpdateToolsPanelLayout(e.NewSize.Width);

    private void UpdateToolsPanelLayout(double width)
    {
        if (AnnotationToolsGrid == null || InkLifetimeGrid == null) return;
        bool narrow = width < 210;
        if (_toolsPanelNarrow == narrow) return;
        _toolsPanelNarrow = narrow;
        foreach (var button in ((StackPanel)ToolsScroll.Content).Children.OfType<Button>().Take(5))
        {
            button.Padding = narrow ? new Thickness(8, 10, 8, 10) : new Thickness(14, 12, 14, 12);
            button.FontSize = narrow ? 12 : 14;
            if (button.Content is StackPanel row && row.Children.Count > 0 && row.Children[0] is FrameworkElement icon)
                icon.Margin = narrow ? new Thickness(0, 0, 6, 0) : new Thickness(0, 0, 12, 0);
        }
        AnnotationToolsGrid.Columns = InkLifetimeGrid.Columns = narrow ? 2 : 4;
        AnnotationToolsGrid.Rows = InkLifetimeGrid.Rows = narrow ? 0 : 1;
        foreach (var button in InkLifetimeGrid.Children.OfType<Button>())
            button.Width = narrow ? 48 : 54;
        foreach (var button in CaptureStarsPanel.Children.OfType<Button>())
        {
            button.Width = narrow ? 28 : 34;
            if (button.Content is Viewbox star) star.Width = star.Height = narrow ? 22 : 27;
        }
        ClearAnnotationsLabel.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        ClearAnnotationsIcon.Margin = narrow ? new Thickness(0) : new Thickness(0, 0, 8, 0);
    }

    private void NormalFooter_MouseEnter(object sender, MouseEventArgs e) => SetFooterExpanded(true);
    private void NormalFooter_MouseLeave(object sender, MouseEventArgs e) => SetFooterExpanded(false);
    private void SetFooterExpanded(bool expanded)
    {
        NormalFooter.Padding = expanded ? new Thickness(20, 10, 20, 10) : new Thickness(12, 3, 12, 3);
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(200);
        void Animate(FrameworkElement target, DependencyProperty property, double to) =>
            target.BeginAnimation(property, new DoubleAnimation(to, duration) { EasingFunction = easing });
        Animate(NormalFooter, HeightProperty, expanded ? 68 : 34);
        foreach (var button in new[] { SettingsIconButton, PresentationModeIconButton })
        {
            Animate(button, WidthProperty, expanded ? 48 : 28);
            Animate(button, HeightProperty, expanded ? 48 : 28);
        }
    }

    private void TogglePresentationMode_Click(object sender, RoutedEventArgs e) =>
        SetPresentationMode(!IsPresentationMode);

    private void TogglePresentationHalfScreen_Click(object sender, RoutedEventArgs e)
        => TogglePresentationHalfScreen();

    private void TogglePresentationHalfScreen()
    {
        if (!IsPresentationMode)
        {
            SetPresentationMode(true, startHalfScreen: true);
            return;
        }
        _presentationHalfScreen = !_presentationHalfScreen;
        ApplyCompactPanelLayout();
        PositionPresentationControlWindow();
    }

    private void TogglePresentationSide_Click(object sender, RoutedEventArgs e)
        => TogglePresentationSide();

    private void TogglePresentationSide()
    {
        if (!IsPresentationMode || !_presentationHalfScreen) return;
        _presentationHalfScreenOnRight = !_presentationHalfScreenOnRight;
        ApplyCompactPanelLayout();
        PositionPresentationControlWindow();
    }

    private void ApplyCompactPanelLayout()
    {
        WorkspaceGrid.ColumnDefinitions[2].Width = new GridLength(_presentationHalfScreen ? 150 : 180);
        CompactToolsGrid.Columns = _presentationHalfScreen ? 2 : 3;
        CompactDrawingGrid.Columns = CompactInkLifetimeGrid.Columns = _presentationHalfScreen ? 2 : 4;
        CompactScreenIcon.Kind = _presentationHalfScreen ? PackIconLucideKind.Maximize : PackIconLucideKind.Minimize;
        string screenAction = _presentationHalfScreen ? "Usar tela inteira" : "Usar meia tela";
        CompactHalfScreenButton.ToolTip = screenAction;
        System.Windows.Automation.AutomationProperties.SetName(CompactHalfScreenButton, screenAction);
        CompactSideButton.IsEnabled = _presentationHalfScreen;
        CompactSideIcon.Kind = _presentationHalfScreenOnRight ? PackIconLucideKind.ArrowLeft : PackIconLucideKind.ArrowRight;
        string sideAction = _presentationHalfScreenOnRight ? "Mover painel para esquerda" : "Mover painel para direita";
        CompactSideButton.ToolTip = _presentationHalfScreen ? sideAction : "Disponível na meia tela";
        System.Windows.Automation.AutomationProperties.SetName(CompactSideButton, sideAction);
        foreach (var button in new[] { CompactExitButton, CompactHalfScreenButton, CompactSideButton })
        {
            button.Width = _presentationHalfScreen ? 36 : 44;
            button.Height = _presentationHalfScreen ? 40 : 42;
        }
        foreach (var button in CompactToolsGrid.Children.OfType<Button>())
        {
            button.Width = _presentationHalfScreen ? 52 : 44;
            button.Height = _presentationHalfScreen ? 50 : 46;
        }
        foreach (var button in CompactDrawingGrid.Children.OfType<Button>())
        {
            button.Width = _presentationHalfScreen ? 52 : 34;
            button.Height = _presentationHalfScreen ? 50 : 40;
        }
        foreach (var button in CompactInkLifetimeGrid.Children.OfType<Button>())
        {
            button.Width = _presentationHalfScreen ? 52 : 34;
            button.Height = _presentationHalfScreen ? 44 : 38;
        }
    }

    private void PositionPresentationControlWindow()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var info = new ControlMonitorInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<ControlMonitorInfo>() };
        if (handle == IntPtr.Zero || !GetMonitorInfo(MonitorFromWindow(handle, 2), ref info))
        {
            WindowState = WindowState.Maximized;
            return;
        }

        var bounds = _presentationHalfScreen ? info.Work : info.Monitor;
        int width = bounds.Right - bounds.Left;
        if (_presentationHalfScreen) width /= 2;
        WindowState = WindowState.Normal;
        int x = bounds.Left + (_presentationHalfScreen && _presentationHalfScreenOnRight ? width : 0);
        SetWindowPos(handle, IntPtr.Zero, x, bounds.Top,
            width, bounds.Bottom - bounds.Top, 0x0004 | 0x0010 | 0x0020);
    }

    private void PresentationMode_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsPresentationMode)
        {
            e.Handled = true;
            if (!e.IsRepeat) SetPresentationMode(false);
            return;
        }
        HandleConfiguredShortcut(e);
        if (!e.Handled && e.Key == Key.Escape && DataContext is ViewModels.MainViewModel vm)
        {
            vm.CancelToolCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => OpenSettings();
    private void OpenSettings()
    {
        var dialog = new SettingsWindow { Owner = this,
            Topmost = Topmost || Presentation.OutputManager.Instance.PresentationWindow?.Topmost == true,
            Height = Math.Min(680, Math.Max(430, ActualHeight - 24)) };
        dialog.ShowDialog();
    }

    public void HandleConfiguredShortcut(KeyEventArgs e)
    {
        if (e.Handled || !IsEnabled || DataContext is not ViewModels.MainViewModel vm) return;
        // Preserve text editing and normal keyboard navigation in inputs.
        if (e.OriginalSource is DependencyObject target && FindAncestor<System.Windows.Controls.Primitives.TextBoxBase>(target) != null) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var action = Services.ShortcutService.FindAction(key, Keyboard.Modifiers);
        if (action == null) return;
        e.Handled = true;
        if (e.IsRepeat) return;
        switch (action)
        {
            case "Freeze": vm.ToggleFreezeCommand.Execute(null); break;
            case "Hide": vm.HidePresentationCommand.Execute(null); break;
            case "SpotlightPreview": PreviewCanvas.ToggleSpotlightPreview(); break;
            case "Spotlight": vm.ToggleSpotlightCommand.Execute(null); break;
            case "Annotation": vm.ToggleAnnotationCommand.Execute(null); break;
            case "Cursor": vm.ToggleCursorHighlightCommand.Execute(null); break;
            case "Clear": vm.ClearAnnotationsCommand.Execute(null); break;
            case "Start": vm.OpenPresentationWindowCommand.Execute(null); break;
            case "Stop": vm.ClosePresentationWindowCommand.Execute(null); break;
            case "OutputFullscreen": Presentation.OutputManager.Instance.ToggleFullscreen(); break;
            case "ControlFullscreen": SetPresentationMode(!IsPresentationMode); break;
            case "ControlHalfScreen": TogglePresentationHalfScreen(); break;
            case "ControlSide": TogglePresentationSide(); break;
            case "Settings": OpenSettings(); break;
            default:
                if (action.StartsWith("Scene") && int.TryParse(action[5..], out var index))
                    vm.SelectSceneByIndexCommand.Execute((index - 1).ToString());
                break;
        }
    }
    /// <summary>
    /// Changes only the control window layout. The existing preview, scene and capture
    /// loop are retained; the audience window and its fullscreen state are untouched.
    /// </summary>
    public void SetPresentationMode(bool enabled, bool startHalfScreen = false)
    {
        if (IsPresentationMode == enabled) return;
        if (enabled)
        {
            _controlRestoreState = WindowState;
            _controlRestoreStyle = WindowStyle;
            _controlRestoreResize = ResizeMode;
            _controlRestoreMinWidth = MinWidth;
            _controlRestoreBounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        }
        IsPresentationMode = enabled;
        if (enabled) { _presentationHalfScreen = startHalfScreen; _presentationHalfScreenOnRight = true; }
        WorkspaceGrid.ColumnDefinitions[0].MinWidth = enabled ? 0 : 160;
        WorkspaceGrid.ColumnDefinitions[2].MinWidth = enabled ? 0 : 160;
        WorkspaceGrid.ColumnDefinitions[1].MinWidth = enabled ? 0 : 240;
        ScenesSplitter.Visibility = ToolsSplitter.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        NormalHeader.Visibility = NormalFooter.Visibility = NormalScenesPanel.Visibility =
            NormalToolsPanel.Visibility = PreviewHeader.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        RootGrid.RowDefinitions[2].Height = new GridLength(enabled ? 0 : 34);
        // Hide the entire properties row without overwriting its selection visibility binding.
        ((Grid)SourcePropertiesPanel.Parent).RowDefinitions[2].Height = enabled ? new GridLength(0) : GridLength.Auto;
        CompactPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        WorkspaceGrid.ColumnDefinitions[0].Width = new GridLength(enabled ? 0 : 280);
        WorkspaceGrid.ColumnDefinitions[2].Width = new GridLength(enabled ? 180 : 280);
        WorkspaceGrid.Margin = new Thickness(enabled ? 8 : 20);
        PreviewPanel.Margin = enabled ? new Thickness(0, 0, 8, 0) : new Thickness(16, 0, 16, 0);
        PreviewPanel.Padding = new Thickness(enabled ? 0 : 16);
        if (enabled)
        {
            MinWidth = 0;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ApplyCompactPanelLayout();
            PositionPresentationControlWindow();
        }
        else
        {
            WindowState = WindowState.Normal;
            WindowStyle = _controlRestoreStyle;
            ResizeMode = _controlRestoreResize;
            if (!_controlRestoreBounds.IsEmpty)
            {
                Left = _controlRestoreBounds.Left; Top = _controlRestoreBounds.Top;
                Width = _controlRestoreBounds.Width; Height = _controlRestoreBounds.Height;
            }
            WindowState = _controlRestoreState;
            MinWidth = _controlRestoreMinWidth;
            ApplyLayoutPreset();
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ControlRect { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ControlMonitorInfo { public int Size; public ControlRect Monitor, Work; public uint Flags; }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref ControlMonitorInfo info);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    private void HeaderGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < 1020;
        Grid.SetRow(StatusPanel, compact ? 1 : 0);
        Grid.SetColumn(StatusPanel, compact ? 0 : 1);
        Grid.SetColumnSpan(StatusPanel, compact ? 3 : 1);
        Grid.SetColumnSpan(BrandBlock, compact ? 2 : 1);
        StatusPanel.Margin = compact ? new Thickness(0, 12, 0, 0) : new Thickness(0, 0, 20, 0);
    }

    private double LayoutFactor => Services.SettingsService.Current.General.LayoutSize switch
    {
        "Compact" => .9,
        "Medium" => 1.15,
        _ => 1.35
    };
    private double EffectiveLayoutFactor
    {
        get
        {
            var settings = Services.SettingsService.Current.General;
            double baseSideWidth = Math.Max(480, settings.ScenePanelWidth + settings.ToolsPanelWidth);
            double roomForSides = Math.Max(0, WorkspaceAvailableWidth - 240);
            return Math.Min(LayoutFactor, Math.Max(.85, roomForSides / baseSideWidth));
        }
    }
    private double WorkspaceAvailableWidth => Math.Max(0, RootGrid.ActualWidth - WorkspaceGrid.Margin.Left - WorkspaceGrid.Margin.Right);
    public void ApplyLayoutPreset()
    {
        if (IsPresentationMode) return;
        double factor = EffectiveLayoutFactor;
        NormalScenesPanel.LayoutTransform = new ScaleTransform(factor, factor);
        NormalToolsPanel.LayoutTransform = new ScaleTransform(factor, factor);
        // Transform the side panels rather than the preview; width grows with content.
        ApplyPanelWidths();
        Services.AppearanceService.ApplyIcons(this);
    }
    private bool _resizingPanels;
    private void Workspace_SizeChanged(object sender, SizeChangedEventArgs e) { if (!IsPresentationMode) ApplyPanelWidths(); }
    private void ApplyPanelWidths()
    {
        if (_resizingPanels || IsPresentationMode || WorkspaceAvailableWidth < 720) return;
        NormalScenesPanel.LayoutTransform = new ScaleTransform(EffectiveLayoutFactor, EffectiveLayoutFactor);
        NormalToolsPanel.LayoutTransform = new ScaleTransform(EffectiveLayoutFactor, EffectiveLayoutFactor);
        _resizingPanels = true;
        try
        {
            double available = Math.Max(480, WorkspaceAvailableWidth - 240);
            double factor = EffectiveLayoutFactor;
            var settings = Services.SettingsService.Current.General;
            double left = Math.Clamp(settings.ScenePanelWidth * factor, 160 * factor, Math.Max(160 * factor, available - 160 * factor));
            double right = Math.Clamp(settings.ToolsPanelWidth * factor, 160 * factor, Math.Max(160 * factor, available - left));
            WorkspaceGrid.ColumnDefinitions[0].MinWidth = 160 * factor;
            WorkspaceGrid.ColumnDefinitions[2].MinWidth = 160 * factor;
            WorkspaceGrid.ColumnDefinitions[1].MinWidth = 240;
            WorkspaceGrid.ColumnDefinitions[0].Width = new GridLength(left);
            WorkspaceGrid.ColumnDefinitions[2].Width = new GridLength(right);
            WorkspaceGrid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        }
        finally { _resizingPanels = false; }
    }
    private void PanelResize_Completed(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (IsPresentationMode) return;
        Services.SettingsService.Current.General.ScenePanelWidth = WorkspaceGrid.ColumnDefinitions[0].ActualWidth / EffectiveLayoutFactor;
        Services.SettingsService.Current.General.ToolsPanelWidth = WorkspaceGrid.ColumnDefinitions[2].ActualWidth / EffectiveLayoutFactor;
        if (Services.SettingsService.Current.General.ScenePanelWidth > 170)
            _expandedSceneWidth = Math.Max(280, Services.SettingsService.Current.General.ScenePanelWidth);
        if (Services.SettingsService.Current.General.ToolsPanelWidth > 170)
            _expandedToolsWidth = Services.SettingsService.Current.General.ToolsPanelWidth;
        ApplyPanelWidths();
    }

    private void PanelSplitter_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (IsPresentationMode) return;
        var settings = Services.SettingsService.Current.General;
        if (ReferenceEquals(sender, ScenesSplitter))
        {
            double current = WorkspaceGrid.ColumnDefinitions[0].ActualWidth / EffectiveLayoutFactor;
            if (current > 170) _expandedSceneWidth = Math.Max(280, current);
            settings.ScenePanelWidth = current <= 170 ? Math.Max(280, _expandedSceneWidth) : 160;
        }
        else
        {
            double current = WorkspaceGrid.ColumnDefinitions[2].ActualWidth / EffectiveLayoutFactor;
            if (current > 170) _expandedToolsWidth = current;
            settings.ToolsPanelWidth = current <= 170 ? _expandedToolsWidth : 160;
        }
        ApplyPanelWidths();
        e.Handled = true;
    }
    private void ToolsHelp_Click(object sender, RoutedEventArgs e) => ShowHelp("Ferramentas");
    private void ScenesHelp_Click(object sender, RoutedEventArgs e) => ShowHelp("Cenas");
    private void PreviewHelp_Click(object sender, RoutedEventArgs e) => ShowHelp("Preview");
    private void ShowHelp(string area) => new HelpWindow(area, this).ShowDialog();
    private int _dragTarget = -1;
    private void PreviewSceneDestination(Point point)
    {
        if (_draggedScene == null || DataContext is not ViewModels.MainViewModel vm) return;
        int insertion = GetSceneInsertionIndex(point), old = vm.Scenes.IndexOf(_draggedScene);
        int target = Math.Clamp(insertion > old ? insertion - 1 : insertion, 0, vm.Scenes.Count - 1);
        if (target == _dragTarget) return;
        _dragTarget = target;
        var draggedItem = ScenesListBox.ItemContainerGenerator.ContainerFromIndex(old) as ListBoxItem;
        double height = draggedItem?.ActualHeight ?? 60;
        for (int i = 0; i < vm.Scenes.Count; i++)
        {
            if (ScenesListBox.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem item) continue;
            if (item.RenderTransform is not TranslateTransform) item.RenderTransform = new TranslateTransform();
            double offset = target < old && i >= target && i < old ? height : target > old && i <= target && i > old ? -height : 0;
            ((TranslateTransform)item.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(offset, TimeSpan.FromMilliseconds(130)));
        }
        if (ScenesListBox.ItemContainerGenerator.ContainerFromIndex(target) is ListBoxItem targetItem)
        {
            var location = targetItem.TranslatePoint(new Point(0, 0), RootGrid);
            location.Y -= targetItem.RenderTransform.Value.OffsetY;
            SceneDropMarker.Margin = new Thickness(location.X, location.Y + (target > old ? targetItem.ActualHeight : 0), 0, 0);
            SceneDropMarker.Width = Math.Max(30, ScenesListBox.ActualWidth - 8);
            SceneDropMarker.Visibility = Visibility.Visible;
        }
    }
    private void ResetLayout_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.MainViewModel vm && vm.SelectedScene != null)
        {
            vm.SelectedScene.SelectedSource = null;
            vm.SelectedScene.AutoSelectLayout();
        }
    }

    private void ScenesListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (FindAncestor<Button>(e.OriginalSource as DependencyObject) != null)
        {
            _draggedScene = null;
            return;
        }

        _sceneDragStartPoint = e.GetPosition(null);
        _draggedScene = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext as Scene;
    }

    private void ScenesListBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_draggedScene == null || e.LeftButton != MouseButtonState.Pressed) return;

        var currentPosition = e.GetPosition(null);
        var movedEnough = Math.Abs(currentPosition.X - _sceneDragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(currentPosition.Y - _sceneDragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance;
        if (!movedEnough) return;

        ShowSceneDragPreview(_draggedScene, e.GetPosition(RootGrid));
        try
        {
            DragDrop.DoDragDrop(ScenesListBox, new DataObject(typeof(Scene), _draggedScene), DragDropEffects.Move);
        }
        finally
        {
            HideSceneDragPreview();
            _draggedScene = null;
        }
    }

    private void ScenesListBox_DragOver(object sender, DragEventArgs e)
    {
        if (SceneDragPreviewCard.Visibility == Visibility.Visible)
        {
            UpdateSceneDragPreviewPosition(e.GetPosition(RootGrid));
        }

        if (e.Data.GetDataPresent(typeof(Scene))) PreviewSceneDestination(e.GetPosition(ScenesListBox));
        e.Effects = e.Data.GetDataPresent(typeof(Scene)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void ScenesListBox_GiveFeedback(object sender, GiveFeedbackEventArgs e)
    {
        Mouse.SetCursor(Cursors.Hand);
        e.UseDefaultCursors = false;
        e.Handled = true;
    }

    private void ScenesListBox_Drop(object sender, DragEventArgs e)
    {
        if (DataContext is not ViewModels.MainViewModel vm) return;

        var draggedScene = e.Data.GetData(typeof(Scene)) as Scene;
        if (draggedScene == null || !vm.Scenes.Contains(draggedScene)) return;

        var insertionIndex = GetSceneInsertionIndex(e.GetPosition(ScenesListBox));
        var oldIndex = vm.Scenes.IndexOf(draggedScene);
        if (oldIndex < 0) return;

        var targetIndex = insertionIndex > oldIndex ? insertionIndex - 1 : insertionIndex;
        targetIndex = Math.Max(0, Math.Min(vm.Scenes.Count - 1, targetIndex));
        vm.MoveScene(draggedScene, targetIndex);
        HideSceneDragPreview();
        e.Handled = true;
    }

    private void ShowSceneDragPreview(Scene scene, Point position)
    {
        SceneDragPreviewCard.DataContext = scene;
        SceneDragPreviewCard.Width = Math.Max(180, ScenesListBox.ActualWidth - 8);
        SceneDragPreviewCard.Visibility = Visibility.Visible;
        SceneDragPreviewCard.UpdateLayout();
        UpdateSceneDragPreviewPosition(position);
    }

    private void HideSceneDragPreview()
    {
        SceneDropMarker.Visibility = Visibility.Collapsed;
        _dragTarget = -1;
        for (int i = 0; i < ScenesListBox.Items.Count; i++)
            if (ScenesListBox.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem item && item.RenderTransform is TranslateTransform transform)
                transform.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(130)));
        SceneDragPreviewCard.Visibility = Visibility.Collapsed;
        SceneDragPreviewCard.DataContext = null;
        Mouse.SetCursor(null);
    }

    private void UpdateSceneDragPreviewPosition(Point windowPosition)
    {
        var width = SceneDragPreviewCard.ActualWidth > 0 ? SceneDragPreviewCard.ActualWidth : SceneDragPreviewCard.Width;
        var height = SceneDragPreviewCard.ActualHeight > 0 ? SceneDragPreviewCard.ActualHeight : 56;
        SceneDragPreviewTransform.X = windowPosition.X - width / 2.0;
        SceneDragPreviewTransform.Y = windowPosition.Y - height / 2.0;
    }

    private int GetSceneInsertionIndex(Point listPoint)
    {
        var count = ScenesListBox.Items.Count;
        if (count == 0) return 0;

        for (int i = 0; i < count; i++)
        {
            if (ScenesListBox.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem item)
                continue;

            var itemTop = item.TranslatePoint(new Point(0, 0), ScenesListBox).Y - item.RenderTransform.Value.OffsetY;
            var itemMiddle = itemTop + item.ActualHeight / 2.0;
            if (listPoint.Y < itemMiddle)
            {
                return i;
            }
        }

        return count;
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
