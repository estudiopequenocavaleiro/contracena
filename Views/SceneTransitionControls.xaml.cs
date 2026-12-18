using System.Windows.Controls;

namespace PresentationApp.Views;

public partial class SceneTransitionControls : UserControl
{
    private bool? _narrow;

    public SceneTransitionControls()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < 205;
            if (_narrow == narrow) return;
            _narrow = narrow;
            ArrangeButtons(TransitionGrid, narrow ? 6 : 5, narrow ? 3 : 5);
            ArrangeButtons(TransitionSpeedGrid, narrow ? 2 : 3, narrow ? 2 : 3);
        };
    }

    // Each row consumes the entire grid width, including incomplete last rows.
    internal static void ArrangeButtons(Grid grid, int columns, int firstRowCount)
    {
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = System.Windows.GridLength.Auto });
        int count = grid.Children.Count;
        if (count > firstRowCount) grid.RowDefinitions.Add(new RowDefinition { Height = System.Windows.GridLength.Auto });
        for (int i = 0; i < count; i++)
        {
            bool second = i >= firstRowCount;
            int rowCount = second ? count - firstRowCount : firstRowCount;
            int span = columns / rowCount;
            Grid.SetRow(grid.Children[i], second ? 1 : 0);
            Grid.SetColumn(grid.Children[i], (second ? i - firstRowCount : i) * span);
            Grid.SetColumnSpan(grid.Children[i], span);
        }
    }
}
