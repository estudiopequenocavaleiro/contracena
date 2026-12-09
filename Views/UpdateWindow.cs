using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace PresentationApp.Views;

/// <summary>Consent and progress windows for Velopack updates.</summary>
public sealed class UpdateWindow : Window
{
    private readonly ProgressBar? _progress;
    private readonly TextBlock? _status;
    public event Action? CancelRequested;

    public UpdateWindow(string version, string? notesUrl, bool progressMode)
    {
        Title = "Atualização · Contracena";
        Width = 460; Height = 270; MinWidth = 390; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBaseBrush");
        Icon = Application.Current.MainWindow?.Icon;

        var panel = new StackPanel();
        var eyebrow = new TextBlock { Text = "CONTRACENA  /  ATUALIZAÇÕES", FontSize = 11, FontWeight = FontWeights.SemiBold };
        eyebrow.SetResourceReference(TextBlock.ForegroundProperty, "AccentPurpleBrush");
        panel.Children.Add(eyebrow);
        var heading = new TextBlock { Text = progressMode ? "Baixando atualização" : "Nova versão disponível", FontSize = 23,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 8) };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        panel.Children.Add(heading);
        var detail = new TextBlock { Text = progressMode ? $"Preparando a versão {version}." :
            $"Versão {version} do canal de testes. O Contracena será reiniciado e uma transmissão em andamento será encerrada.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        panel.Children.Add(detail);

        if (progressMode)
        {
            _status = new TextBlock { Text = "Iniciando download…", Margin = new Thickness(0, 0, 0, 6) };
            _status.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            panel.Children.Add(_status);
            _progress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 10, Margin = new Thickness(0, 0, 0, 16) };
            panel.Children.Add(_progress);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (!progressMode && notesUrl != null)
        {
            var notes = MakeButton("Notas da versão", "SecondaryButtonStyle");
            notes.Click += (_, _) => Process.Start(new ProcessStartInfo(notesUrl) { UseShellExecute = true });
            notes.Margin = new Thickness(0, 0, 8, 0);
            actions.Children.Add(notes);
        }
        var later = MakeButton(progressMode ? "Cancelar download" : "Depois", "SecondaryButtonStyle");
        later.Margin = new Thickness(0, 0, 8, 0);
        later.Click += (_, _) => { if (progressMode) CancelRequested?.Invoke(); else DialogResult = false; };
        actions.Children.Add(later);
        if (!progressMode)
        {
            var accept = MakeButton("Atualizar", "PrimaryButtonStyle");
            accept.Click += (_, _) => DialogResult = true;
            actions.Children.Add(accept);
        }
        panel.Children.Add(actions);

        var card = new Border { Child = panel, Padding = new Thickness(22), Margin = new Thickness(16), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
        Content = card;
    }

    public void SetProgress(int percent)
    {
        if (_progress != null) _progress.Value = percent;
        if (_status != null) _status.Text = $"Baixando… {percent}%";
    }

    private static Button MakeButton(string label, string style) => new()
    {
        Content = label, Style = (Style)Application.Current.FindResource(style), Padding = new Thickness(12, 8, 12, 8)
    };
}
