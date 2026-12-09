using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using MahApps.Metro.IconPacks;
using PresentationApp.Presentation;

namespace PresentationApp.Models;

/// <summary>
/// Represents a scene containing multiple sources to be displayed together.
/// A scene is what the audience sees when selected.
/// </summary>
public class Scene : INotifyPropertyChanged
{
    private string _id = Guid.NewGuid().ToString();
    public string Id
    {
        get => _id;
        set { _id = value; OnPropertyChanged(); }
    }

    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set { _name = value; OnPropertyChanged(); }
    }

    private PackIconLucideKind _iconKind = PackIconLucideKind.Box;
    public PackIconLucideKind IconKind
    {
        get => _iconKind;
        set { _iconKind = value; OnPropertyChanged(); }
    }

    private Color _accentColor = Color.FromRgb(79, 107, 255);
    public Color AccentColor
    {
        get => _accentColor;
        set
        {
            _accentColor = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AccentBrush));
            OnPropertyChanged(nameof(SceneCardBrush));
            OnPropertyChanged(nameof(SceneBorderBrush));
        }
    }

    public Brush AccentBrush => new SolidColorBrush(AccentColor);
    public Brush SceneCardBrush => new SolidColorBrush(Color.FromArgb(34, AccentColor.R, AccentColor.G, AccentColor.B));
    public Brush SceneBorderBrush => new SolidColorBrush(Color.FromArgb(105, AccentColor.R, AccentColor.G, AccentColor.B));

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; OnPropertyChanged(); }
    }

    private SourceBase? _selectedSource;
    public SourceBase? SelectedSource
    {
        get => _selectedSource;
        set
        {
            // Keep handles and selection border synchronized for every caller, including deselection.
            if (_selectedSource != null) _selectedSource.IsSelected = false;
            _selectedSource = value;
            foreach (var source in Sources) source.IsSelected = ReferenceEquals(source, value);
            OnPropertyChanged();
        }
    }

    private SceneLayout _layout = SceneLayout.Single;
    public SceneLayout Layout
    {
        get => _layout;
        set
        {
            _layout = value;
            OnPropertyChanged();
            RecalculateLayoutBounds();
        }
    }

    /// <summary>
    /// All sources contained in this scene.
    /// </summary>
    public ObservableCollection<SourceBase> Sources { get; set; } = new();

    public Scene() { }

    public Scene(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Automatically picks a layout based on visible source count:
    /// 1 source = Single, 2 = SideBySide, 3-4 = Grid2x2, 5+ = Grid3x3.
    /// </summary>
    public void AutoSelectLayout()
    {
        int visibleCount = Sources.Count(s => s.IsVisible);
        Layout = visibleCount switch
        {
            0 or 1 => SceneLayout.Single,
            2 => SceneLayout.SideBySide,
            3 or 4 => SceneLayout.Grid2x2,
            _ => SceneLayout.Grid3x3
        };
    }

    /// <summary>
    /// Recalculates LayoutBounds for all visible sources based on current layout.
    /// </summary>
    public void RecalculateLayoutBounds(int canvasWidth = 1920, int canvasHeight = 1080)
    {
        var visibleSources = Sources.Where(s => s.IsVisible).OrderBy(s => s.ZIndex).ToList();
        if (visibleSources.Count == 0) return;

        var rects = LayoutCalculator.Calculate(Layout, visibleSources.Count, canvasWidth, canvasHeight);
        for (int i = 0; i < visibleSources.Count && i < rects.Length; i++)
        {
            visibleSources[i].LayoutBounds = rects[i];
        }
    }

    /// <summary>
    /// Creates a deep copy of this scene.
    /// </summary>
    public Scene Clone()
    {
        var clone = new Scene(Name + " (copia)");
        clone.IconKind = IconKind;
        clone.AccentColor = AccentColor;
        foreach (var source in Sources)
        {
            if (source is WindowSource ws)
            {
                clone.Sources.Add(new WindowSource
                {
                    Name = ws.Name,
                    WindowHandle = ws.WindowHandle,
                    ProcessName = ws.ProcessName,
                    WindowTitle = ws.WindowTitle,
                    Bounds = ws.Bounds,
                    IsVisible = ws.IsVisible,
                    ZIndex = ws.ZIndex,
                    LayoutBounds = ws.LayoutBounds
                });
            }
            else if (source is MonitorSource ms)
            {
                clone.Sources.Add(new MonitorSource
                {
                    Name = ms.Name,
                    DeviceName = ms.DeviceName,
                    MonitorIndex = ms.MonitorIndex,
                    Bounds = ms.Bounds,
                    IsVisible = ms.IsVisible,
                    ZIndex = ms.ZIndex,
                    LayoutBounds = ms.LayoutBounds
                });
            }
            else if (source is RegionSource rs)
            {
                clone.Sources.Add(new RegionSource
                {
                    Name = rs.Name,
                    Region = rs.Region,
                    Bounds = rs.Bounds,
                    IsVisible = rs.IsVisible,
                    ZIndex = rs.ZIndex,
                    LayoutBounds = rs.LayoutBounds
                });
            }
            else if (source is ImageSource iss)
            {
                clone.Sources.Add(new ImageSource
                {
                    Name = iss.Name,
                    FilePath = iss.FilePath,
                    Bounds = iss.Bounds,
                    IsVisible = iss.IsVisible,
                    ZIndex = iss.ZIndex,
                    LayoutBounds = iss.LayoutBounds
                });
            }
        }
        clone.Layout = Layout;
        return clone;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
