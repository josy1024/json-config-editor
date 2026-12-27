using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Dropdown einer Karte (<c>options</c> im Descriptor).</summary>
public sealed class OptionFieldViewModel : ObservableObject
{
    private readonly ConfigField _field;
    private readonly Func<bool> _canEdit;
    private readonly Func<JsonNode?> _current;
    private readonly Action<JsonNode> _save;
    private OptionItemViewModel? _selected;

    /// <param name="current">Wert, der gelten soll. Auch einer, der noch nicht gespeichert ist.</param>
    /// <param name="save">Der User hat gewählt.</param>
    internal OptionFieldViewModel(ConfigField field, Func<bool> canEdit, Func<JsonNode?> current, Action<JsonNode> save)
    {
        _field = field;
        _canEdit = canEdit;
        _current = current;
        _save = save;
    }

    public ObservableCollection<OptionItemViewModel> Items { get; } = [];

    /// <summary>Gewählter Eintrag. Setzen durch den User speichert sofort.</summary>
    public OptionItemViewModel? Selected
    {
        get => _selected;
        set
        {
            if (value == null || ReferenceEquals(value, _selected)) return;
            if (value.Option == null || !_canEdit()) { OnPropertyChanged(); return; } // ⚠-Eintrag ist nicht wählbar
            _selected = value;
            OnPropertyChanged();
            _save(value.Option.Value.DeepClone());
            Load(); // ⚠-Eintrag verschwindet, sobald etwas Gültiges gewählt ist
        }
    }

    /// <summary>Der Wert in der Datei steht nicht in der Auswahl.</summary>
    public bool HasUnknown => Items.Any(o => o.IsUnknown);
    public string? ValueToolTip => _selected is { } s ? $"Wert in der Datei: {s.ValueText}" : null;

    internal void Load()
    {
        if (!_field.HasOptions) return;
        var current = _current();
        var selected = _field.OptionFor(current);
        Items.Clear();
        if (current is not null && selected is null)
            Items.Add(new OptionItemViewModel(null, $"⚠ {TextOf(current)} (unbekannt)", "Steht nicht in der Auswahl. Die App nimmt vermutlich ihren Standard.", TextOf(current)));
        foreach (var o in _field.Options) Items.Add(new OptionItemViewModel(o, o.Label, o.Description, o.ValueText));
        _selected = selected != null ? Items.First(i => i.Option == selected) : Items.FirstOrDefault(i => i.IsUnknown);
        OnAllChanged();
    }

    private static string TextOf(JsonNode n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : n.ToJsonString();
}

/// <summary>Ein Eintrag im Dropdown. Option null = unbekannter Wert aus der Datei (nur Anzeige).</summary>
public sealed record OptionItemViewModel(ConfigOption? Option, string Label, string? Description, string ValueText)
{
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool IsUnknown => Option == null;
}
