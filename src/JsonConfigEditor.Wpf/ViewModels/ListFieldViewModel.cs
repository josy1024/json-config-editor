using System.Collections.ObjectModel;
using System.Windows.Input;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Liste einer Karte: Zeilen zeigen und mit ▲ ▼ umsortieren.</summary>
public sealed class ListFieldViewModel : ObservableObject
{
    private readonly ConfigField _field;
    private readonly IFieldHost _host;
    private readonly Action _saved;
    private readonly Action<string> _failed;
    private readonly RetryingAction _move = new();
    private int _selectedIndex = -1;

    internal ListFieldViewModel(ConfigField field, IFieldHost host, Action saved, Action<string> failed)
    {
        _field = field;
        _host = host;
        _saved = saved;
        _failed = failed;
    }

    public ObservableCollection<ListItemViewModel> Items { get; } = [];
    public bool HasItems => Items.Count > 0;
    public string Summary => _field.ArrayCount == 0 ? "Keine Einträge" : _field.ArrayCount == 1 ? "1 Eintrag" : $"{_field.ArrayCount} Einträge";
    public bool CanReorder => _field.CanReorder && !_host.IsReadOnly && _host.Document.UserFileError == null;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set => Set(ref _selectedIndex, value);
    }

    /// <summary>Läuft nach jedem gelungenen Verschieben, die View setzt damit den Fokus.</summary>
    internal Action? Moved { get; set; }

    /// <summary>Verschieben wartet auf die gesperrte Datei. So lange sind ▲ ▼ aus, die Zeilen zeigen noch den alten Stand.</summary>
    internal bool IsMoving => _move.IsWaiting;

    internal void Load()
    {
        if (_field.Kind != FieldKind.Array) return;
        var items = ConfigList.Items(_field);
        Items.Clear();
        foreach (var item in items) Items.Add(new ListItemViewModel(this, item, items.Count));
        OnAllChanged();
    }

    /// <summary>Eintrag um <paramref name="delta"/> verschieben.</summary>
    internal void Move(ListItemViewModel row, int delta)
    {
        if (!CanReorder || IsMoving) return;
        var to = row.Index + delta;
        if (to < 0 || to >= Items.Count) return;
        _move.Start(
            wait => ConfigWriter.MoveItem(_host.Document, _field.Key, row.Index, row.Item.Node, delta, wait),
            () =>
            {
                Load();
                _saved();
                SelectedIndex = to; // Auswahl und Fokus wandern mit
                Moved?.Invoke();
            },
            ex =>
            {
                Log.Warn($"{_field.Key} nicht verschoben ({_host.Document.Paths.UserFile}): {ex.Message}");
                if (ex is ListChangedException) _host.ReloadNow();
                _failed(ex is ListChangedException
                    ? "Liste wurde inzwischen geändert und neu geladen, bitte nochmal."
                    : "Nicht verschoben: " + ex.Message); // die Liste bleibt, wie sie in der Datei steht
                CommandManager.InvalidateRequerySuggested();
            });
        if (IsMoving) CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Fenster schließt: ein wartendes Verschieben jetzt erledigen.</summary>
    internal void Flush() => _move.Flush();
}

/// <summary>Eine Zeile einer Liste mit ▲ ▼.</summary>
public sealed class ListItemViewModel
{
    private readonly ListFieldViewModel _owner;

    public ListItemViewModel(ListFieldViewModel owner, ConfigListItem item, int count)
    {
        _owner = owner;
        Item = item;
        Count = count;
        UpCommand = new RelayCommand(() => _owner.Move(this, -1), () => CanUp);
        DownCommand = new RelayCommand(() => _owner.Move(this, +1), () => CanDown);
    }

    public ConfigListItem Item { get; }
    public int Index => Item.Index;
    public int Count { get; }
    public string Number => $"{Index + 1}.";
    public string Label => Item.Label;
    public string? Detail => Item.Detail;
    public string ToolTip => Item.ToolTip;
    public bool CanReorder => _owner.CanReorder;
    public bool CanUp => CanReorder && !_owner.IsMoving && Index > 0;
    public bool CanDown => CanReorder && !_owner.IsMoving && Index < Count - 1;
    public string AutomationName => $"{Label}, Position {Index + 1} von {Count}";
    public string UpName => $"{Label} nach oben";
    public string DownName => $"{Label} nach unten";

    public ICommand UpCommand { get; }
    public ICommand DownCommand { get; }

    /// <summary>Alt+↑ / Alt+↓ in der Liste.</summary>
    public void Move(int delta) => _owner.Move(this, delta);
}
