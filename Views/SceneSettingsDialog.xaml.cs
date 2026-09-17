using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MahApps.Metro.IconPacks;
using PresentationApp.Models;

namespace PresentationApp.Views;

public partial class SceneSettingsDialog : Window
{
    private readonly Scene _scene;

    public ObservableCollection<SceneIconOption> IconOptions { get; } = new()
    {
        new("Cena", PackIconLucideKind.Box),
        new("Tela", PackIconLucideKind.Monitor),
        new("Apresentacao", PackIconLucideKind.Presentation),
        new("Projetor", PackIconLucideKind.Projector),
        new("Video", PackIconLucideKind.Video),
        new("Imagem", PackIconLucideKind.Image),
        new("Livro", PackIconLucideKind.BookOpen),
        new("Anotacao", PackIconLucideKind.PenLine),
        new("Ideia", PackIconLucideKind.Lightbulb),
        new("Quadro", PackIconLucideKind.LayoutDashboard),
        new("Grupo", PackIconLucideKind.Users),
        new("Favorita", PackIconLucideKind.Star)
    };

    public ObservableCollection<SceneColorOption> ColorOptions { get; } = new()
    {
        new("Azul", Color.FromRgb(79, 107, 255)),
        new("Verde", Color.FromRgb(34, 197, 94)),
        new("Rosa", Color.FromRgb(236, 72, 153)),
        new("Amarelo", Color.FromRgb(250, 204, 21)),
        new("Ciano", Color.FromRgb(56, 189, 248)),
        new("Roxo", Color.FromRgb(168, 85, 247)),
        new("Laranja", Color.FromRgb(249, 115, 22)),
        new("Grafite", Color.FromRgb(100, 116, 139))
    };

    public string SceneName { get; set; }
    public PackIconLucideKind SelectedIconKind { get; set; }
    public Color SelectedColor { get; set; }

    public SceneSettingsDialog(Scene scene)
    {
        _scene = scene;
        SceneName = scene.Name;
        SelectedIconKind = scene.IconKind;
        SelectedColor = scene.AccentColor;
        UpdateIconSelection();
        UpdateColorSelection();

        InitializeComponent();
        DataContext = this;
    }

    private void IconOption_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is not SceneIconOption option) return;

        SelectedIconKind = option.Kind;
        UpdateIconSelection();
    }

    private void ColorOption_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is not SceneColorOption option) return;

        SelectedColor = option.Color;
        UpdateColorSelection();
    }

    private void UpdateIconSelection()
    {
        foreach (var option in IconOptions)
        {
            option.IsSelected = option.Kind == SelectedIconKind;
        }
    }

    private void UpdateColorSelection()
    {
        foreach (var option in ColorOptions)
        {
            option.IsSelected = option.Color == SelectedColor;
        }
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        var name = SceneName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Digite um nome para a cena.", "Cena sem nome",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _scene.Name = name;
        _scene.IconKind = SelectedIconKind;
        _scene.AccentColor = SelectedColor;
        DialogResult = true;
    }
}

public sealed class SceneIconOption : INotifyPropertyChanged
{
    private bool _isSelected;

    public string Label { get; }
    public PackIconLucideKind Kind { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public SceneIconOption(string label, PackIconLucideKind kind)
    {
        Label = label;
        Kind = kind;
    }

    public override string ToString() => Label;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class SceneColorOption : INotifyPropertyChanged
{
    private bool _isSelected;

    public string Label { get; }
    public Color Color { get; }
    public Brush Brush { get; }
    public Brush CheckBrush { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public SceneColorOption(string label, Color color)
    {
        Label = label;
        Color = color;
        Brush = new SolidColorBrush(color);
        CheckBrush = GetContrastBrush(color);
    }

    public override string ToString() => Label;

    private static Brush GetContrastBrush(Color color)
    {
        double luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
        return luminance > 0.6 ? Brushes.Black : Brushes.White;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
