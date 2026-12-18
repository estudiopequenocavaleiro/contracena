using System.Windows.Input;

namespace PresentationApp.Services;

/// <summary>Stable action IDs keep saved shortcuts independent of translated labels.</summary>
public static class ShortcutService
{
    public sealed record Definition(string Id, string Label, string DefaultGesture);
    public static IReadOnlyList<Definition> Definitions { get; } = BuildDefinitions();
    private static IReadOnlyList<Definition> BuildDefinitions()
    {
        var list = new List<Definition>
        {
            new("Freeze", "Ferramentas · Congelar / descongelar", "F"),
            new("Hide", "Ferramentas · Ocultar / exibir", "H"),
            new("SpotlightPreview", "Painel · Ampliar preview do spotlight", "Shift+S"),
            new("Spotlight", "Ferramentas · Spotlight", "S"),
            new("Annotation", "Ferramentas · Anotações", "A"),
            new("Cursor", "Ferramentas · Cursor", "C"),
            new("Clear", "Ferramentas · Limpar anotações", "Shift+A"),
            new("Start", "Transmissão · Iniciar", "T"),
            new("Stop", "Transmissão · Encerrar", "Shift+T"),
            new("OutputFullscreen", "Transmissão · Alternar tela cheia", "F1"),
            new("ControlFullscreen", "Painel · Modo apresentação", "F2"),
            new("ControlHalfScreen", "Painel · Alternar meia tela", "F3"),
            new("ControlSide", "Painel · Trocar lado da meia tela", "F4"),
            new("Settings", "Painel · Configurações", "Ctrl+F12")
        };
        for (int i = 1; i <= 10; i++)
            list.Add(new($"Scene{i}", $"Cenas · Posição {i}", $"Ctrl+{i % 10}"));
        return list;
    }

    public static Dictionary<string, string> Effective(IDictionary<string, string>? saved)
    {
        var result = new Dictionary<string, string>();
        foreach (var item in Definitions)
            result[item.Id] = saved != null && saved.TryGetValue(item.Id, out var text) ? text ?? "" : item.DefaultGesture;
        return result;
    }

    // WPF KeyGesture rejects unmodified letters. Our router supports them without
    // using InputBindings, while keeping the saved format compatible with old settings.
    public sealed record Gesture(Key Key, ModifierKeys Modifiers);

    public static string Format(Key key, ModifierKeys modifiers)
    {
        var keyText = new KeyConverter().ConvertToInvariantString(key) ?? "";
        var prefix = new ModifierKeysConverter().ConvertToInvariantString(modifiers) ?? "";
        return string.IsNullOrEmpty(prefix) ? keyText : prefix + "+" + keyText;
    }

    public static bool TryParse(string text, out Gesture? gesture)
    {
        gesture = null;
        try
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var split = text.LastIndexOf('+');
            var key = (Key)new KeyConverter().ConvertFromInvariantString(text[(split + 1)..])!;
            var modifiers = split < 0 ? ModifierKeys.None
                : (ModifierKeys)new ModifierKeysConverter().ConvertFromInvariantString(text[..split])!;
            if (key is Key.None or Key.Escape or Key.Tab or Key.Enter
                or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
                or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System or Key.ImeProcessed or Key.DeadCharProcessed
                || modifiers.HasFlag(ModifierKeys.Windows)
                || (key == Key.F4 && modifiers.HasFlag(ModifierKeys.Alt))) return false;
            bool letterOrNumber = (key >= Key.A && key <= Key.Z)
                || (key >= Key.D0 && key <= Key.D9) || (key >= Key.NumPad0 && key <= Key.NumPad9);
            if (!letterOrNumber && !(key >= Key.F1 && key <= Key.F24)
                && (modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return false;
            gesture = new(key, modifiers);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Reassignment is transactional; declining a conflict leaves the draft untouched.</summary>
    public static bool Assign(IDictionary<string, string> values, string id, string text, bool replace, out string? error)
    {
        error = null;
        if (!Definitions.Any(d => d.Id == id) || !TryParse(text, out var gesture))
        { error = "Atalho inválido ou reservado."; return false; }
        var conflicts = values.Where(p => p.Key != id && TryParse(p.Value, out var other) && other == gesture).Select(p => p.Key).ToList();
        if (conflicts.Count > 0 && !replace)
        {
            error = "Este atalho já está em uso por: " + string.Join(", ", conflicts.Select(key => Definitions.First(d => d.Id == key).Label));
            return false;
        }
        foreach (var conflict in conflicts) values[conflict] = "";
        values[id] = Format(gesture!.Key, gesture.Modifiers);
        return true;
    }
    public static string? Validate(IDictionary<string, string> shortcuts)
    {
        var used = new Dictionary<(Key, ModifierKeys), string>();
        foreach (var definition in Definitions)
        {
            if (!shortcuts.TryGetValue(definition.Id, out var text) || string.IsNullOrWhiteSpace(text)) continue;
            if (!TryParse(text, out var gesture)) return $"Atalho inválido ou reservado: {definition.Label}.";
            var key = (gesture!.Key, gesture.Modifiers);
            if (used.TryGetValue(key, out var previous))
                return $"Conflito entre {previous} e {definition.Label}: {text}.";
            used[key] = definition.Label;
        }
        return null;
    }

    public static string? FindAction(Key key, ModifierKeys modifiers)
    {
        foreach (var item in Effective(SettingsService.Current.Shortcuts))
            if (TryParse(item.Value, out var gesture) && gesture!.Key == key && gesture.Modifiers == modifiers)
                return item.Key;
        return null;
    }
}
