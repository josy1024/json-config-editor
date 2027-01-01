using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Input;
using System.Windows.Threading;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Eine Karte. Favorit und Abschnitt zeigen dieselbe Instanz, also immer denselben Wert.</summary>
public sealed class FieldViewModel : ObservableObject
{
    private readonly IFieldHost _owner;
    private readonly DispatcherTimer _commitTimer;
    private string _text = "";
    private string? _error;
    private bool _isVisible = true;

    // Prüfen, Speichern, Merken bei gesperrter Datei: steht in Core, hier laufen nur die Timer dazu
    private readonly FieldEdit _edit;
    private readonly DispatcherTimer _retryTimer;
    // Zurücksetzen, das auf die gesperrte Datei wartet
    private readonly RetryingAction _reset = new();

    public FieldViewModel(ConfigField field, EditorViewModel owner) : this(field, (IFieldHost)owner) { }

    internal FieldViewModel(ConfigField field, IFieldHost owner)
    {
        Field = field;
        _owner = owner;
        _edit = new FieldEdit(owner.Document, field);
        _commitTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _commitTimer.Tick += (_, _) => FlushPending();
        _retryTimer = new DispatcherTimer();
        _retryTimer.Tick += (_, _) => { _retryTimer.Stop(); AfterSave(_edit.Retry()); };
        ResetCommand = new RelayCommand(Reset, () => CanReset);
        ToggleFavoriteCommand = new RelayCommand(() => _owner.ToggleFavorite(this), () => CanToggleFavorite);
        OpenInEditorCommand = new RelayCommand(() => _owner.OpenUserFile());
        PathField = new PathFieldViewModel(field, owner, () => _text, path => { Text = path; FlushPending(); });
        OptionField = new OptionFieldViewModel(field, () => CanEdit, () => _edit.HasUnsaved ? _edit.Unsaved : Field.EffectiveValue, SaveNow);
        ListField = new ListFieldViewModel(field, owner, () => { Error = null; _owner.OnFieldSaved(this); RaiseState(); }, message => Error = message);
        LoadFromModel();
    }

    public ConfigField Field { get; }
    // Je Feldart ein eigener Teil. Es gibt immer alle, sichtbar ist der passende (IsPath, IsOptions, IsList)
    public PathFieldViewModel PathField { get; }
    public OptionFieldViewModel OptionField { get; }
    public ListFieldViewModel ListField { get; }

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
    public bool IsList => Field.Kind == FieldKind.Array;
    public bool IsArray => Field.Kind is FieldKind.Array or FieldKind.Object;

    public bool IsLocked => Field.IsLocked;
    public bool RestartRequired => Field.RestartRequired;
    public bool CanEdit => Field.IsEditable && !_owner.IsReadOnly;
    public bool IsReadOnlyField => !CanEdit;
    public bool IsFavorite => Field.IsFavorite;
    public bool IsAdvanced => Field.Advanced;
    /// <summary>Im .env-Modus kein Stern: Favoriten bräuchten Metadaten in der Datei, die gibt es dort nicht.</summary>
    public bool ShowFavorite => !_owner.Document.IsEnv;
    public bool CanToggleFavorite => ShowFavorite && !_owner.IsReadOnly && _owner.Document.UserFileError == null;
    public string FavoriteGlyph => IsFavorite ? Icons.StarFill : Icons.Star;
    public string FavoriteToolTip => IsFavorite ? "Favorit entfernen" : "Als Favorit markieren";
    public string FavoriteAutomationName => IsFavorite ? $"Favorit entfernen: {Label}" : $"Als Favorit markieren: {Label}";
    /// <summary>Schloss nur bei IT-Sperre oder read-only, nicht bei Listen (die gehen im Texteditor).</summary>
    public bool ShowLock => Field.IsLocked || Field.ReadOnly || _owner.IsReadOnly;
    public bool IsChanged => Field.IsChanged;
    /// <summary>.env: Zurücksetzen nur, wenn der Wert vom Standard abweicht (der Key bleibt immer stehen).</summary>
    public bool CanReset => Field.HasUser && CanEdit && (!_owner.Document.IsEnv || Field.IsChanged);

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
        get => _edit.HasUnsaved && _edit.Unsaved is JsonValue uv && uv.TryGetValue<bool>(out var b) ? b : Field.BoolValue ?? false;
        set
        {
            if (value == BoolValue || !CanEdit) return;
            SaveNow(JsonValue.Create(value));
        }
    }

    /// <summary>Schalter und Dropdown speichern sofort, ohne Pause wie beim Tippen.</summary>
    private void SaveNow(JsonNode value)
    {
        _reset.Cancel(); // neue Eingabe gewinnt gegen ein wartendes Zurücksetzen
        AfterSave(_edit.Save(value));
    }

    public string Text
    {
        get => _text;
        set
        {
            if (!Set(ref _text, value)) return;
            if (!CanEdit) return;
            _reset.Cancel();
            _commitTimer.Stop();
            if (_edit.SetText(value)) _commitTimer.Start();
            Error = _edit.Error;
            OnPropertyChanged(nameof(InfoText));
        }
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

    public bool IsVisible
    {
        get => _isVisible;
        set => Set(ref _isVisible, value);
    }

    public ICommand ResetCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand OpenInEditorCommand { get; }

    // ---------------------------------------------------------------- Ablauf

    /// <summary>Wert aus dem Modell neu anzeigen (nach Laden, Reset, externer Änderung).</summary>
    public void LoadFromModel()
    {
        _commitTimer.Stop();
        _retryTimer.Stop();
        _text = _edit.Load();
        _error = null;
        PathField.Check();
        ListField.Load();
        OptionField.Load();
        OnAllChanged();
    }

    /// <summary>Von außen geändert: übernehmen, außer der User tippt gerade in genau diesem Feld.</summary>
    public void RefreshFromModel()
    {
        if (_edit.CanRefresh) LoadFromModel();
    }

    /// <summary>Wert eingegeben, aber noch nicht in der Datei (Speichern schlug fehl, neuer Versuch läuft).</summary>
    public bool HasUnsaved => _edit.HasUnsaved || _reset.IsWaiting || ListField.IsMoving;

    internal void RefreshFavoriteState()
    {
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(CanToggleFavorite));
        OnPropertyChanged(nameof(FavoriteGlyph));
        OnPropertyChanged(nameof(FavoriteToolTip));
        OnPropertyChanged(nameof(FavoriteAutomationName));
    }

    /// <summary>Beim Verlassen des Felds sofort speichern.</summary>
    /// <param name="wait">Fenster schließt: bei gesperrter Datei kurz warten statt später nochmal zu versuchen.</param>
    public void FlushPending(bool wait = false)
    {
        _commitTimer.Stop();
        if (!_edit.IsPending) _retryTimer.Stop(); // gemerkter Wert: Flush versucht es jetzt gleich
        AfterSave(_edit.Flush(wait));
        if (!wait) return;
        _reset.Flush();
        ListField.Flush();
    }

    /// <summary>Ergebnis eines Speicherversuchs anzeigen und den Timer für den nächsten stellen.</summary>
    private void AfterSave(SaveOutcome outcome)
    {
        if (outcome == SaveOutcome.Nothing) return;
        Error = _edit.Error;
        if (outcome is SaveOutcome.Saved or SaveOutcome.Rejected) _retryTimer.Stop();
        else if (outcome == SaveOutcome.RetryLater)
        {
            _retryTimer.Interval = _edit.RetryDelay;
            _retryTimer.Start();
        }
        if (outcome == SaveOutcome.Saved) _owner.OnFieldSaved(this);
        PathField.Check();
        if (outcome != SaveOutcome.Invalid) RaiseState();
    }

    private void Reset()
    {
        // Ein getippter, noch nicht gespeicherter Wert darf nicht nach dem Zurücksetzen in die Datei
        _commitTimer.Stop();
        _retryTimer.Stop();
        _reset.Start(
            wait => ConfigWriter.Reset(_owner.Document, Key, wait),
            () =>
            {
                _owner.OnFieldSaved(this);
                LoadFromModel();
            },
            ex =>
            {
                Error = "Nicht zurückgesetzt: " + ex.Message;
                Log.Warn($"{Key} nicht zurückgesetzt: {ex.Message}");
                if (_edit.HasUnsaved) _retryTimer.Start();
            });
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

    /// <summary>Zeilentexte der Liste, die Suche findet auch die.</summary>
    internal IEnumerable<string> ListLabels => ListField.Items.Select(i => i.Label);

    public bool Matches(string search) => FieldFilter.Matches(Field, search, SectionLabel, ListLabels);
}
