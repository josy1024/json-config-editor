using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Input;
using System.Windows.Threading;
using JsonConfigEditor.Core;
using Microsoft.Win32;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Eine Karte. Favorit und Abschnitt zeigen dieselbe Instanz, also immer denselben Wert.</summary>
public sealed class FieldViewModel : ObservableObject
{
    private readonly EditorViewModel _owner;
    private readonly DispatcherTimer _commitTimer;
    private string _text = "";
    private string? _error;
    private PathCheckResult? _pathCheck;
    private bool _isVisible = true;
    private bool _pending;

    // Speichern ging schief (Datei gesperrt …): Wert merken und später nochmal versuchen, statt ihn still zu verlieren
    private const int MaxRetries = 20;
    private readonly DispatcherTimer _retryTimer;
    private bool _hasUnsaved;
    private JsonNode? _unsaved;
    private int _retries;

    public FieldViewModel(ConfigField field, EditorViewModel owner)
    {
        Field = field;
        _owner = owner;
        _commitTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _commitTimer.Tick += (_, _) => FlushPending();
        _retryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _retryTimer.Tick += (_, _) => { _retryTimer.Stop(); if (_hasUnsaved && !_pending) Commit(_unsaved); };
        ResetCommand = new RelayCommand(Reset, () => CanReset);
        ToggleFavoriteCommand = new RelayCommand(() => _owner.ToggleFavorite(this), () => CanToggleFavorite);
        BrowseCommand = new RelayCommand(Browse, () => CanEdit);
        OpenInEditorCommand = new RelayCommand(() => _owner.OpenUserFile());
        OpenFolderCommand = new RelayCommand(OpenFolder, () => ResolvedPath != null);
        CopyPathCommand = new RelayCommand(CopyPath, () => ResolvedPath != null);
        LoadFromModel();
    }

    public ConfigField Field { get; }
    public string Key => Field.Key;
    public string Label => Field.Label;
    public string? Description => Field.Description;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Field.Description);
    public string? Unit => Field.Unit;

    private bool _isJumpTarget;
    /// <summary>Gerade per --search angesprungen: die Karte bekommt kurz einen Rahmen.</summary>
    public bool IsJumpTarget { get => _isJumpTarget; internal set => Set(ref _isJumpTarget, value); }

    public string SectionLabel => _owner.SectionLabel(Field.Section);

    public bool IsOptions => Field.HasOptions;
    public bool IsBool => Field.Kind == FieldKind.Bool && !IsOptions;
    public bool IsNumber => Field.Kind is FieldKind.Int or FieldKind.Number && !IsOptions;
    public bool IsText => Field.Kind == FieldKind.String && !IsOptions;
    public bool IsPath => Field.Kind == FieldKind.Path && !IsOptions;
    public bool IsArray => Field.Kind is FieldKind.Array or FieldKind.Object;

    public bool IsLocked => Field.IsLocked;
    public bool RestartRequired => Field.RestartRequired;
    public bool CanEdit => Field.IsEditable && !_owner.IsReadOnly;
    public bool IsReadOnlyField => !CanEdit;
    public bool IsFavorite => Field.IsFavorite;
    public bool IsAdvanced => Field.Advanced;
    public bool CanToggleFavorite => !_owner.IsReadOnly && _owner.Document.UserFileError == null;
    public string FavoriteGlyph => IsFavorite ? Icons.StarFill : Icons.Star;
    public string FavoriteToolTip => IsFavorite ? "Favorit entfernen" : "Als Favorit markieren";
    public string FavoriteAutomationName => IsFavorite ? $"Favorit entfernen: {Label}" : $"Als Favorit markieren: {Label}";
    /// <summary>Schloss nur bei IT-Sperre oder read-only, nicht bei Listen (die gehen im Texteditor).</summary>
    public bool ShowLock => Field.IsLocked || Field.ReadOnly || _owner.IsReadOnly;
    public bool IsChanged => Field.IsChanged;
    public bool CanReset => Field.HasUser && CanEdit;

    public string LockToolTip => Field.IsLocked ? "Gesperrt durch die IT" : Field.ReadOnly ? "Nur lesen" : "";

    public string OriginText => Field.Origin switch
    {
        ValueOrigin.Machine => "IT-Vorgabe",
        ValueOrigin.User => Field.IsChanged ? "Eigener Wert" : "= Standard",
        ValueOrigin.Locked => "IT gesperrt",
        _ => "",
    };
    public bool ShowOrigin => OriginText.Length > 0;
    public bool OriginIsUser => Field.Origin == ValueOrigin.User;

    public string DefaultText
    {
        get
        {
            if (!Field.HasDefault) return "";
            var d = Field.DefaultValue;
            if (Field.OptionFor(d) is { } opt)
                return opt.Label == opt.ValueText ? $"Standard: {opt.Label}" : $"Standard: {opt.Label} ({opt.ValueText})";
            var s =d is JsonValue v && v.TryGetValue<string>(out var str) ? str : d?.ToJsonString() ?? "null";
            return s.Length == 0 && Field.EmptyMeans != null ? $"Standard: leer = {Field.EmptyMeans}" : $"Standard: {s}";
        }
    }

    // ---------------------------------------------------------------- Werte

    public bool BoolValue
    {
        // noch nicht gespeichert: den gewollten Wert zeigen, nicht den alten
        get => _hasUnsaved && _unsaved is JsonValue uv && uv.TryGetValue<bool>(out var b) ? b : Field.BoolValue ?? false;
        set
        {
            if (value == BoolValue || !CanEdit) return;
            Commit(JsonValue.Create(value));
        }
    }

    public string Text
    {
        get => _text;
        set
        {
            if (!Set(ref _text, value)) return;
            if (!CanEdit) return;
            if (FieldValidator.TryParse(Field, value, CultureInfo.CurrentCulture, out _, out var err) || IsPath)
            {
                Error = null;
                _pending = true;
                _commitTimer.Stop();
                _commitTimer.Start();
            }
            else
            {
                _pending = false;
                _commitTimer.Stop();
                Error = err;
            }
            OnPropertyChanged(nameof(InfoText));
        }
    }

    public string ArraySummary => Field.ArrayCount == 0 ? "Keine Einträge" : Field.ArrayCount == 1 ? "1 Eintrag" : $"{Field.ArrayCount} Einträge";

    // ---------------------------------------------------------------- Auswahl

    public System.Collections.ObjectModel.ObservableCollection<OptionItemViewModel> OptionItems { get; } = [];

    private OptionItemViewModel? _selectedOptionItem;
    /// <summary>Gewählter Eintrag. Setzen durch den User speichert sofort.</summary>
    public OptionItemViewModel? SelectedOptionItem
    {
        get => _selectedOptionItem;
        set
        {
            if (value == null || ReferenceEquals(value, _selectedOptionItem)) return;
            if (value.Option == null || !CanEdit) { OnPropertyChanged(); return; } // ⚠-Eintrag ist nicht wählbar
            _selectedOptionItem = value;
            OnPropertyChanged();
            Commit(value.Option.Value.DeepClone());
            LoadOptions(); // ⚠-Eintrag verschwindet, sobald etwas Gültiges gewählt ist
        }
    }

    public bool HasUnknownOption => IsOptions && OptionItems.Any(o => o.Option == null);
    public string? OptionValueToolTip => _selectedOptionItem is { } s ? $"Wert in der Datei: {s.ValueText}" : null;

    private void LoadOptions()
    {
        if (!IsOptions) return;
        // noch nicht gespeichert (Retry läuft): den gewollten Wert zeigen
        var current = _hasUnsaved ? _unsaved : Field.EffectiveValue;
        var selected = Field.OptionFor(current);
        OptionItems.Clear();
        if (current is not null && selected is null)
            OptionItems.Add(new OptionItemViewModel(null, $"⚠ {OptionText(current)} (unbekannt)", "Steht nicht in der Auswahl. Die App nimmt vermutlich ihren Standard.", OptionText(current)));
        foreach (var o in Field.Options) OptionItems.Add(new OptionItemViewModel(o, o.Label, o.Description, o.ValueText));
        _selectedOptionItem = selected != null ? OptionItems.First(i => i.Option == selected) : OptionItems.FirstOrDefault(i => i.Option == null);
        OnPropertyChanged(nameof(SelectedOptionItem));
        OnPropertyChanged(nameof(HasUnknownOption));
        OnPropertyChanged(nameof(OptionValueToolTip));
    }

    private static string OptionText(JsonNode n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : n.ToJsonString();

    // ---------------------------------------------------------------- Liste

    public bool IsList => Field.Kind == FieldKind.Array;
    public bool HasListItems => IsList && ListItems.Count > 0;
    public bool CanReorder => Field.CanReorder && !_owner.IsReadOnly && _owner.Document.UserFileError == null;
    public System.Collections.ObjectModel.ObservableCollection<ListItemViewModel> ListItems { get; } = [];

    private int _selectedListIndex = -1;
    public int SelectedListIndex
    {
        get => _selectedListIndex;
        set => Set(ref _selectedListIndex, value);
    }

    private void LoadList()
    {
        if (!IsList) return;
        var items = ConfigList.Items(Field);
        ListItems.Clear();
        foreach (var item in items) ListItems.Add(new ListItemViewModel(this, item, items.Count));
        OnPropertyChanged(nameof(HasListItems));
        OnPropertyChanged(nameof(ArraySummary));
        OnPropertyChanged(nameof(CanReorder));
    }

    /// <summary>Eintrag um <paramref name="delta"/> verschieben. true = verschoben (Fokus wandert mit).</summary>
    internal bool Move(ListItemViewModel row, int delta)
    {
        if (!CanReorder) return false;
        var to = row.Index + delta;
        if (to < 0 || to >= ListItems.Count) return false;
        try
        {
            ConfigWriter.MoveItem(_owner.Document, Key, row.Index, row.Item.Node, delta);
            Error = null;
            LoadList();
            _owner.OnFieldSaved(this);
            RaiseState();
            SelectedListIndex = to; // Auswahl und Fokus wandern mit (View setzt den Fokus)
            return true;
        }
        catch (ListChangedException ex)
        {
            Log.Warn(ex.Message);
            _owner.ReloadNow();
            Error = "Liste wurde inzwischen geändert und neu geladen, bitte nochmal.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or ConfigEditorException or IOException or UnauthorizedAccessException)
        {
            // gesperrte Datei: kein Retry, der Klick ist schnell wiederholt und die Liste bleibt, wie sie in der Datei steht
            Error = "Nicht verschoben: " + ex.Message;
            Log.Warn($"{Key} nicht verschoben ({_owner.Document.Paths.UserFile}): {ex.Message}");
        }
        return false;
    }

    public string? Error
    {
        get => _error;
        private set
        {
            if (Set(ref _error, value)) OnPropertyChanged(nameof(HasError));
        }
    }
    public bool HasError => _error != null;

    /// <summary>zeroMeans / emptyMeans / Standardwert als graue Info.</summary>
    public string? InfoText
    {
        get
        {
            if (IsNumber && Field.ZeroMeans != null && double.TryParse(_text, NumberStyles.Float, CultureInfo.CurrentCulture, out var d) && d == 0)
                return $"0 = {Field.ZeroMeans}";
            if ((IsText || IsPath) && Field.EmptyMeans != null && string.IsNullOrWhiteSpace(_text))
                return $"leer = {Field.EmptyMeans}";
            return null;
        }
    }

    public string? PathStatus => _pathCheck?.Message;
    public string? ExpandedPath =>
        _pathCheck?.Expanded is { } e && !string.Equals(e, _text, StringComparison.OrdinalIgnoreCase) ? e : null;
    public bool PathOk => _pathCheck?.Severity == PathSeverity.Ok;
    public bool PathWarning => _pathCheck?.Severity == PathSeverity.Warning;
    public bool PathError => _pathCheck?.Severity == PathSeverity.Error;
    public bool HasPathStatus => IsPath && _pathCheck != null && _pathCheck.Severity != PathSeverity.Info;

    public bool IsVisible
    {
        get => _isVisible;
        set => Set(ref _isVisible, value);
    }

    public ICommand ResetCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand OpenInEditorCommand { get; }
    /// <summary>Pfadfeld: Ordner im Explorer öffnen (bei Dateien: Ordner mit markierter Datei).</summary>
    public ICommand OpenFolderCommand { get; }
    public ICommand CopyPathCommand { get; }

    /// <summary>Wirksamer Pfad (Umgebungsvariablen und relativ aufgelöst), null wenn leer.</summary>
    public string? ResolvedPath => !IsPath ? null
        : _pathCheck?.Expanded is { Length: > 0 } e ? e
        : string.IsNullOrWhiteSpace(_text) ? null
        : Environment.ExpandEnvironmentVariables(_text.Trim());

    public string OpenFolderTooltip => Field.PathKind == PathKind.File ? "Ordner öffnen, Datei markieren" : "Ordner öffnen";

    // ---------------------------------------------------------------- Ablauf

    /// <summary>Wert aus dem Modell neu anzeigen (nach Laden, Reset, externer Änderung).</summary>
    public void LoadFromModel()
    {
        _commitTimer.Stop();
        _pending = false;
        ClearUnsaved();
        _text = FieldValidator.Format(Field, CultureInfo.CurrentCulture);
        _error = null;
        CheckPath();
        LoadList();
        LoadOptions();
        OnAllChanged();
    }

    /// <summary>Von außen geändert: übernehmen, außer der User tippt gerade in genau diesem Feld.</summary>
    public void RefreshFromModel()
    {
        if (_pending || _hasUnsaved) return;
        LoadFromModel();
    }

    /// <summary>Wert eingegeben, aber noch nicht in der Datei (Speichern schlug fehl, neuer Versuch läuft).</summary>
    public bool HasUnsaved => _hasUnsaved;

    private void ClearUnsaved()
    {
        _retryTimer.Stop();
        _hasUnsaved = false;
        _unsaved = null;
        _retries = 0;
    }

    internal void RefreshFavoriteState()
    {
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(CanToggleFavorite));
        OnPropertyChanged(nameof(FavoriteGlyph));
        OnPropertyChanged(nameof(FavoriteToolTip));
        OnPropertyChanged(nameof(FavoriteAutomationName));
    }

    /// <summary>Beim Verlassen des Felds sofort speichern.</summary>
    public void FlushPending()
    {
        _commitTimer.Stop();
        if (!_pending)
        {
            // Feld verlassen, Enter, Fenster zu: ausstehenden Wert sofort nochmal versuchen
            if (_hasUnsaved)
            {
                _retryTimer.Stop();
                Commit(_unsaved);
            }
            return;
        }
        _pending = false;
        if (!FieldValidator.TryParse(Field, _text, CultureInfo.CurrentCulture, out var value, out var err))
        {
            Error = err;
            CheckPath();
            return;
        }
        Commit(value);
    }

    private void Commit(JsonNode? value)
    {
        try
        {
            ConfigWriter.Set(_owner.Document, Key, value);
            ClearUnsaved();
            Error = null;
            _owner.OnFieldSaved(this);
        }
        catch (Exception ex) when (ex is InvalidOperationException)
        {
            // gesperrt, read-only, Liste: wird auch beim nächsten Versuch nichts
            ClearUnsaved();
            Error = "Nicht gespeichert: " + ex.Message;
            Log.Warn($"{Key} nicht gespeichert ({_owner.Document.Paths.UserFile}): {ex.Message}");
        }
        catch (Exception ex) when (ex is ConfigEditorException or IOException or UnauthorizedAccessException)
        {
            // Datei gerade gesperrt oder halb geschrieben: merken und gleich nochmal
            if (!_hasUnsaved) Log.Warn($"{Key} nicht gespeichert ({_owner.Document.Paths.UserFile}), versuche es weiter: {ex.Message}");
            _hasUnsaved = true;
            _unsaved = value?.DeepClone();
            if (++_retries < MaxRetries)
            {
                Error = "Noch nicht gespeichert, neuer Versuch läuft: " + ex.Message;
                _retryTimer.Start();
            }
            else
            {
                Error = "Nicht gespeichert: " + ex.Message + " – Feld verlassen oder Enter versucht es nochmal.";
                _retries = 0;
            }
        }
        CheckPath();
        RaiseState();
    }

    private void Reset()
    {
        try
        {
            ConfigWriter.Reset(_owner.Document, Key);
            _owner.OnFieldSaved(this);
            LoadFromModel();
        }
        catch (Exception ex) when (ex is ConfigEditorException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Error = "Nicht zurückgesetzt: " + ex.Message;
            Log.Warn($"{Key} nicht zurückgesetzt: {ex.Message}");
        }
    }

    private void Browse()
    {
        var current = _pathCheck?.Expanded ?? Environment.ExpandEnvironmentVariables(_text);
        if (Field.PathKind == PathKind.Folder)
        {
            var dlg = new OpenFolderDialog { Title = Label, Multiselect = false };
            if (Directory.Exists(current)) dlg.InitialDirectory = current;
            if (dlg.ShowDialog() == true) ApplyBrowsed(dlg.FolderName);
        }
        else
        {
            var dlg = new OpenFileDialog { Title = Label, CheckFileExists = Field.MustExist };
            var dir = Path.GetDirectoryName(current);
            if (dir != null && Directory.Exists(dir)) dlg.InitialDirectory = dir;
            if (dlg.ShowDialog() == true) ApplyBrowsed(dlg.FileName);
        }
    }

    private void OpenFolder()
    {
        if (ResolvedPath is not { } path) return;
        try
        {
            if (Field.PathKind == PathKind.File && File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
                return;
            }
            var wanted = Field.PathKind == PathKind.File || File.Exists(path) ? Path.GetDirectoryName(path) : path;
            // Ordner gibt's (noch) nicht: nächsten vorhandenen darüber öffnen
            var dir = wanted;
            while (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) dir = Path.GetDirectoryName(dir);
            if (string.IsNullOrEmpty(dir))
            {
                _owner.Info($"{wanted} gibt's nicht.");
                return;
            }
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            if (!string.Equals(dir, wanted, StringComparison.OrdinalIgnoreCase))
                _owner.Info($"{wanted} gibt's noch nicht, geöffnet: {dir}");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or ArgumentException or InvalidOperationException)
        {
            _owner.Info("Ordner nicht zu öffnen: " + ex.Message);
        }
    }

    private void CopyPath()
    {
        if (ResolvedPath is not { } path) return;
        try
        {
            System.Windows.Clipboard.SetText(path);
            _owner.Info("Pfad kopiert: " + path);
        }
        catch (System.Runtime.InteropServices.ExternalException ex) { _owner.Info("Zwischenablage gerade belegt: " + ex.Message); }
    }

    private void ApplyBrowsed(string path)
    {
        Text = path;
        FlushPending();
    }

    private void CheckPath()
    {
        if (!IsPath) return;
        var baseDir = Path.GetDirectoryName(_owner.Document.Paths.BaseFile);
        _pathCheck = PathChecker.Check(Field, _text, baseDir);
        OnPropertyChanged(nameof(PathStatus));
        OnPropertyChanged(nameof(ExpandedPath));
        OnPropertyChanged(nameof(PathOk));
        OnPropertyChanged(nameof(PathWarning));
        OnPropertyChanged(nameof(PathError));
        OnPropertyChanged(nameof(HasPathStatus));
    }

    private void RaiseState()
    {
        OnPropertyChanged(nameof(BoolValue));
        OnPropertyChanged(nameof(OriginText));
        OnPropertyChanged(nameof(ShowOrigin));
        OnPropertyChanged(nameof(OriginIsUser));
        OnPropertyChanged(nameof(CanReset));
        OnPropertyChanged(nameof(IsChanged));
        OnPropertyChanged(nameof(InfoText));
        CommandManager.InvalidateRequerySuggested();
    }

    public bool Matches(string search) =>
        Label.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || Key.Contains(search, StringComparison.OrdinalIgnoreCase)
        || (Description?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || SectionLabel.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || ListItems.Any(i => i.Label.Contains(search, StringComparison.CurrentCultureIgnoreCase))
        || Field.Options.Any(o => o.Label.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                                  || o.ValueText.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                                  || (o.Description?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false));
}

/// <summary>Ein Eintrag im Dropdown. Option null = unbekannter Wert aus der Datei (nur Anzeige).</summary>
public sealed record OptionItemViewModel(ConfigOption? Option, string Label, string? Description, string ValueText)
{
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool IsUnknown => Option == null;
}

/// <summary>Eine Zeile einer Liste mit ▲ ▼.</summary>
public sealed class ListItemViewModel
{
    private readonly FieldViewModel _owner;

    public ListItemViewModel(FieldViewModel owner, ConfigListItem item, int count)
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
    public bool CanUp => CanReorder && Index > 0;
    public bool CanDown => CanReorder && Index < Count - 1;
    public string AutomationName => $"{Label}, Position {Index + 1} von {Count}";
    public string UpName => $"{Label} nach oben";
    public string DownName => $"{Label} nach unten";

    public System.Windows.Input.ICommand UpCommand { get; }
    public System.Windows.Input.ICommand DownCommand { get; }

    /// <summary>Alt+↑ / Alt+↓ in der Liste.</summary>
    public bool Move(int delta) => _owner.Move(this, delta);
}
