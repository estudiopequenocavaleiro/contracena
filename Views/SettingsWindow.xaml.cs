using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PresentationApp.Services;

namespace PresentationApp.Views;

public partial class SettingsWindow : Window
{
    public sealed class ShortcutRow : INotifyPropertyChanged
    {
        public string Id { get; init; } = "";
        public string Label { get; init; } = "";
        private string _gesture = "";
        public string Gesture { get => _gesture; set { _gesture = value; PropertyChanged?.Invoke(this, new(nameof(Gesture))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    public ObservableCollection<ShortcutRow> Rows { get; } = new();
    public string VersionText => "Versão " + (typeof(SettingsWindow).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "local");

    public string Theme { get; set; } = SettingsService.Current.General.Theme;
    public bool IsDark { get => Theme != "Light"; set { if (value) Theme = "Dark"; } }
    public bool IsLight { get => Theme == "Light"; set { if (value) Theme = "Light"; } }
        public string LayoutSize { get; set; } = SettingsService.Current.General.LayoutSize;
    public bool Compact { get => LayoutSize == "Compact"; set { if (value) LayoutSize = "Compact"; } }
    public bool Medium { get => LayoutSize == "Medium"; set { if (value) LayoutSize = "Medium"; } }
    public bool Large { get => LayoutSize == "Large"; set { if (value) LayoutSize = "Large"; } }
    public string CursorShape { get; set; } = SettingsService.Current.General.CursorShape;
    public bool Circle { get => CursorShape == "Circle"; set { if (value) CursorShape = "Circle"; } }
    public bool Ring { get => CursorShape == "Ring"; set { if (value) CursorShape = "Ring"; } }
    public bool Pointer { get => CursorShape == "Pointer"; set { if (value) CursorShape = "Pointer"; } }
    public bool Square { get => CursorShape == "Square"; set { if (value) CursorShape = "Square"; } }
    public double CursorRadius { get; set; } = SettingsService.Current.General.CursorRadius;
    public SettingsWindow()
    {
        InitializeComponent();
        var values = ShortcutService.Effective(SettingsService.Current.Shortcuts);
        foreach (var definition in ShortcutService.Definitions)
            Rows.Add(new() { Id = definition.Id, Label = definition.Label, Gesture = values[definition.Id] });
        DataContext = this;
    }

    private void Shortcut_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Tab or Key.Escape) return;
        if (e.IsRepeat) { e.Handled = true; return; }
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift) return;
        try
        {
            var text = ShortcutService.Format(key, Keyboard.Modifiers);
            if (!ShortcutService.TryParse(text, out _)) throw new ArgumentException();
            var row = (ShortcutRow)((TextBox)sender).DataContext;
            var draft = Draft();
            if (!ShortcutService.Assign(draft, row.Id, text, false, out var conflict))
            {
                if (MessageBox.Show(this, conflict + "\n\nTransferir para " + row.Label + "? A ação anterior ficará sem atalho.",
                    "Substituir atalho", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;
                if (!ShortcutService.Assign(draft, row.Id, text, true, out _)) return;
            }
            foreach (var item in Rows) item.Gesture = draft[item.Id];
            ValidationMessage.Text = ShortcutService.Validate(Draft()) ?? "";
        }
        catch { ValidationMessage.Text = "Use letras, números, teclas F ou combinações Ctrl/Alt. Esc, Tab, Enter, Win e Alt+F4 são reservados."; }
    }
    public Dictionary<string, string> Draft() => Rows.ToDictionary(r => r.Id, r => r.Gesture);
    private void ClearShortcut_Click(object sender, RoutedEventArgs e)
    {
        ((ShortcutRow)((Button)sender).DataContext).Gesture = "";
        ValidationMessage.Text = ShortcutService.Validate(Draft()) ?? "";
    }
    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in Rows) row.Gesture = ShortcutService.Definitions.First(d => d.Id == row.Id).DefaultGesture;
        ValidationMessage.Text = "Padrões restaurados no formulário. Clique em Salvar para aplicar.";
    }
    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        try { await UpdateService.CheckForUpdatesAsync(this); }
        finally { button.IsEnabled = true; }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var values = Draft();
        var error = ShortcutService.Validate(values);
        if (error != null) { ValidationMessage.Text = error; return; }
        var previous = SettingsService.Current.Shortcuts;
        var oldGeneral = SettingsService.Current.General;
        var next = System.Text.Json.JsonSerializer.Deserialize<PresentationApp.Settings.GeneralSettings>(System.Text.Json.JsonSerializer.Serialize(oldGeneral))!;
        next.Theme = Theme; next.LayoutSize = LayoutSize;
        next.CursorShape = CursorShape; next.CursorRadius = Math.Clamp(CursorRadius, 12, 64);
        SettingsService.Current.General = next;
        SettingsService.Current.Shortcuts = values;
        if (!SettingsService.Current.TrySave(out error))
        {
            SettingsService.Current.Shortcuts = previous;
            SettingsService.Current.General = oldGeneral;
            ValidationMessage.Text = "Não foi possível salvar: " + error;
            return;
        }
        AppearanceService.Apply();
        if (Application.Current.MainWindow is MainWindow main) main.ApplyLayoutPreset();
        DialogResult = true;
    }
}
