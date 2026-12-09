using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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

    public MainWindow()
    {
        InitializeComponent();
        PreviewKeyDown += PresentationMode_PreviewKeyDown;
        PreviewMouseDown += ClearSourceSelectionOnOutsideClick;
        Loaded += (_, _) => { ApplyLayoutPreset(); Services.AppearanceService.ApplyIcons(this); };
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

    private void TogglePresentationMode_Click(object sender, RoutedEventArgs e) =>
        SetPresentationMode(!IsPresentationMode);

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
    public void SetPresentationMode(bool enabled)
    {
        if (IsPresentationMode == enabled) return;
        if (enabled)
        {
            _controlRestoreState = WindowState;
            _controlRestoreStyle = WindowStyle;
            _controlRestoreResize = ResizeMode;
            _controlRestoreBounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        }
        IsPresentationMode = enabled;
        WorkspaceGrid.ColumnDefinitions[0].MinWidth = enabled ? 0 : 220;
        WorkspaceGrid.ColumnDefinitions[2].MinWidth = enabled ? 0 : 260;
        WorkspaceGrid.ColumnDefinitions[1].MinWidth = enabled ? 0 : 240;
        ScenesSplitter.Visibility = ToolsSplitter.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        NormalHeader.Visibility = NormalFooter.Visibility = NormalScenesPanel.Visibility =
            NormalToolsPanel.Visibility = PreviewHeader.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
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
            // Query the monitor before changing chrome/state. SetWindowPos uses physical
            // pixels so a secondary monitor need not share the primary monitor's DPI.
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            var info = new ControlMonitorInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<ControlMonitorInfo>() };
            bool hasMonitor = handle != IntPtr.Zero && GetMonitorInfo(MonitorFromWindow(handle, 2), ref info);
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            if (hasMonitor)
                SetWindowPos(handle, IntPtr.Zero, info.Monitor.Left, info.Monitor.Top,
                    info.Monitor.Right - info.Monitor.Left, info.Monitor.Bottom - info.Monitor.Top,
                    0x0004 | 0x0010 | 0x0020);
            else WindowState = WindowState.Maximized;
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
            double left = Math.Clamp(settings.ScenePanelWidth * factor, 220 * factor, Math.Max(220 * factor, available - 260 * factor));
            double right = Math.Clamp(settings.ToolsPanelWidth * factor, 260 * factor, Math.Max(260 * factor, available - left));
            WorkspaceGrid.ColumnDefinitions[0].MinWidth = 220 * factor;
            WorkspaceGrid.ColumnDefinitions[2].MinWidth = 260 * factor;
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
        ApplyPanelWidths();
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
