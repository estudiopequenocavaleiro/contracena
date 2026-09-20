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

        // Trace window lifecycle to help diagnose unexpected closes
        Loaded += (s, e) => LoggingService.Log($"MainWindow.Loaded (Title='{Title}')");
        Closing += (s, e) => LoggingService.Log("MainWindow.Closing");
        Closed += (s, e) => LoggingService.Log("MainWindow.Closed");
        Activated += (s, e) => LoggingService.Log($"MainWindow.Activated");
        Deactivated += (s, e) => LoggingService.Log("MainWindow.Deactivated");
    }

    private void HeaderGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < 1020;
        Grid.SetRow(StatusPanel, compact ? 1 : 0);
        Grid.SetColumn(StatusPanel, compact ? 0 : 1);
        Grid.SetColumnSpan(StatusPanel, compact ? 3 : 1);
        Grid.SetColumnSpan(BrandBlock, compact ? 2 : 1);
        StatusPanel.Margin = compact ? new Thickness(0, 12, 0, 0) : new Thickness(0, 0, 20, 0);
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

            var itemTop = item.TranslatePoint(new Point(0, 0), ScenesListBox).Y;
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
