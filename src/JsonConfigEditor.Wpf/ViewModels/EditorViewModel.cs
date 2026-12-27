using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Threading;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Ganzer Editor: verbindet Dokument, Filter, Banner und Dateiüberwachung mit dem Fenster.</summary>
public sealed class EditorViewModel : ObservableObject, IFieldHost, IDisposable
{
    private readonly List<FieldViewModel> _all = [];
    private readonly HashSet<string> _savedKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _infoTimer;
    private readonly DispatcherTimer _jumpTimer;
    private FieldViewModel? _jumpTarget;
    private readonly UserFileCommands _userFile;
    private readonly UserFileWatcher? _watcher;
    private readonly UserFileSync? _sync;
    private readonly RetryingAction _favoriteWrite = new();
    private readonly RetryingAction _reload = new();
    private List<string>? _wantedFavorites;
    private string _search = "";
    private FieldView _view = FieldView.All;
    private bool _showAdvanced;
    private ChipViewModel? _chip;
    private string? _info;
    private int _columns = 2;

    public EditorViewModel(ConfigEditorOptions options)
    {
        Options = options;
        _userFile = new UserFileCommands(() => Document, Info, ShowReplacedFile);
        _infoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _infoTimer.Tick += (_, _) => { _infoTimer.Stop(); InfoMessage = null; };
        _jumpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _jumpTimer.Tick += (_, _) => Highlight(null);

        OpenUserFileCommand = new RelayCommand(OpenUserFile);
        OpenUserFolderCommand = new RelayCommand(_userFile.OpenFolder);
        BackupBrokenCommand = new RelayCommand(_userFile.BackupBroken);
        RestoreLastGoodCommand = new RelayCommand(_userFile.RestoreLastGood, () => CanRestoreLastGood);
        ReloadCommand = new RelayCommand(ReloadFromDisk);
        ClearSearchCommand = new RelayCommand(() => SearchText = "");

        OpenOtherCommand = new RelayCommand(() => OpenOtherRequested?.Invoke(this, EventArgs.Empty));
        ToggleDebugCommand = new RelayCommand(() => ShowDebug = !ShowDebug);
        CopyDebugCommand = new RelayCommand(CopyDebug);
        OpenLogCommand = new RelayCommand(OpenLog, () => Log.Enabled);
        OpenRepoCommand = new RelayCommand(() => { if (!AppInfo.OpenUrl(AppInfo.RepoUrl)) Info("Browser startet nicht: " + AppInfo.RepoUrl); });

        try
        {
            Document = ConfigDocument.Load(options);
        }
        catch (ConfigEditorException ex)
        {
            LoadError = ex.Message;
            LoadErrorCode = ex.ExitCode;
            Log.Warn("Laden fehlgeschlagen: " + ex.Message);
            return;
        }
        Document.CheckWritable();
        Log.Info($"Geöffnet: {Document.Paths.UserFile} (Basis {Document.Paths.BaseFile})"
                 + (Document.WriteBlockedReason != null ? " – nur Ansicht: " + Document.WriteBlockedReason : ""));
        _sync = new UserFileSync(Document);
        Build();
        _watcher = new UserFileWatcher(Document.Paths.UserFile, ReloadFromDisk);
    }

    public ConfigEditorOptions Options { get; }
    public ConfigDocument Document { get; private set; } = null!;
    public string? LoadError { get; }
    public int LoadErrorCode { get; }
    public bool HasLoadError => LoadError != null;
    public bool IsReadOnly => Document?.ReadOnly ?? true;
    /// <summary>User-Datei nicht beschreibbar: Editor zeigt nur an.</summary>
    public string? WriteBlockedReason => Document?.WriteBlockedReason;
    public bool HasWriteBlocked => WriteBlockedReason != null;
    /// <summary>Mit --readonly gestartet.</summary>
    public bool IsReadOnlyByOption => Options.ReadOnly && !HasLoadError;

    /// <summary>Host kann "Andere Einstellungen öffnen…" anbieten (die EXE tut das).</summary>
    public bool CanOpenOther { get => _canOpenOther; set => Set(ref _canOpenOther, value); }
    private bool _canOpenOther;
    public ICommand OpenOtherCommand { get; }
    public event EventHandler? OpenOtherRequested;

    public string Title => Document?.Title ?? "Einstellungen";
    public string AppName => Document?.Paths.AppName ?? "Einstellungen";
    public string UserFilePath => Document?.Paths.UserFile ?? "";
    public string Version => AppInfo.Version;
    public string VersionText => AppInfo.VersionText;
    public string RepoUrl => AppInfo.RepoUrl;
    public string VersionTooltip => $"{AppInfo.RepoUrl}  ·  F3: Debug-Infos";

    // ---------------------------------------------------------------- F3 Debug

    private bool _showDebug;
    private string _debugText = "";

    /// <summary>F3: Aufruf, Version, verwendete JSON-Dateien. Wird beim Öffnen frisch aufgebaut.</summary>
    public bool ShowDebug
    {
        get => _showDebug;
        set
        {
            if (value) DebugText = DebugInfo.Build(this);
            Set(ref _showDebug, value);
        }
    }

    public string DebugText
    {
        get => _debugText;
        private set => Set(ref _debugText, value);
    }

    public ICommand ToggleDebugCommand { get; }
    public ICommand CopyDebugCommand { get; }
    public ICommand OpenLogCommand { get; }
    public ICommand OpenRepoCommand { get; }

    private void CopyDebug()
    {
        try
        {
            System.Windows.Clipboard.SetText(DebugInfo.Build(this));
            Info("Debug-Infos in der Zwischenablage");
        }
        catch (System.Runtime.InteropServices.ExternalException ex) { Info("Zwischenablage gerade belegt: " + ex.Message); }
    }

    private void OpenLog()
    {
        var file = Log.CurrentFile;
        try
        {
            if (File.Exists(file)) TextFileOpener.Open(file);
            else if (Directory.Exists(Log.Directory)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Log.Directory}\"") { UseShellExecute = true });
            else Info("Noch kein Log da: " + file);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Info("Log nicht zu öffnen: " + ex.Message);
        }
    }

    public ObservableCollection<SectionViewModel> Sections { get; } = [];
    public ObservableCollection<FieldViewModel> Favorites { get; } = [];
    public ObservableCollection<ChipViewModel> Chips { get; } = [];
    public ObservableCollection<NavItem> NavItems { get; } = [];
    public IReadOnlyList<string> Warnings => Document?.Warnings ?? [];
    public bool HasWarnings => Warnings.Count > 0;
    public string WarningsTitle => Warnings.Count == 1 ? "1 Hinweis zur Konfiguration" : $"{Warnings.Count} Hinweise zur Konfiguration";

    public string? UserFileError => Document?.UserFileError;
    public bool HasUserFileError => UserFileError != null;

    /// <summary>Kaputte Datei und gültiger letzter Stand (.bak) da: zurückholen statt bei null anfangen.</summary>
    public bool CanRestoreLastGood => HasUserFileError && !IsReadOnly && LastGoodTime != null;
    private DateTime? LastGoodTime => Document != null ? ConfigWriter.LastGoodTime(Document) : null;
    public string RestoreLastGoodLabel => LastGoodTime is { } t ? $"Letzten guten Stand wiederherstellen ({t:dd.MM. HH:mm})" : "Letzten guten Stand wiederherstellen";
    public ICommand RestoreLastGoodCommand { get; }

    /// <summary>Felder, deren Wert noch nicht in der Datei ist (Speichern schlug fehl).</summary>
    public IReadOnlyList<FieldViewModel> UnsavedFields => _all.Where(f => f.HasUnsaved).ToList();
    public string? RootHint => Document?.RootHint;
    public bool HasRootHint => !string.IsNullOrWhiteSpace(RootHint);

    public bool HasFavorites => Favorites.Count > 0;
    public int TotalCount => _all.Count(f => FieldFilter.IsListed(f.Field));
    public int FilteredCount => _all.Count(f => f.IsVisible);
    public int FavoriteCount => Favorites.Count;
    public int ChangedCount => _all.Count(f => f.IsChanged);
    public string SearchPlaceholder => $"{TotalCount} Einstellungen durchsuchen";
    public string SearchResultLabel => $"{FilteredCount} Treffer";
    public string ChangedLabel => $"Geändert · {ChangedCount}";
    public bool NothingFound => !HasLoadError && Sections.All(s => !s.IsVisible);

    public int Columns
    {
        get => _columns;
        set => Set(ref _columns, value);
    }

    public string SearchText
    {
        get => _search;
        set
        {
            if (Set(ref _search, value ?? "")) { OnPropertyChanged(nameof(HasSearch)); ApplyFilter(); }
        }
    }
    public bool HasSearch => _search.Length > 0;

    // Drei Schalter in der Oberfläche, ein Zustand dahinter
    public bool ShowAll { get => _view == FieldView.All; set => SetView(FieldView.All, value); }
    public bool ShowChangedOnly { get => _view == FieldView.Changed; set => SetView(FieldView.Changed, value); }
    public bool ShowFavoritesOnly { get => _view == FieldView.Favorites; set => SetView(FieldView.Favorites, value); }

    /// <summary>Einschalten wählt die Ansicht, Ausschalten der gewählten geht zurück auf "Alle".</summary>
    private void SetView(FieldView view, bool on)
    {
        if (on == (_view == view)) return;
        if (!on && view == FieldView.All) return; // "Alle" geht nur aus, wenn etwas anderes gewählt wird
        _view = on ? view : FieldView.All;
        OnPropertyChanged(nameof(ShowAll));
        OnPropertyChanged(nameof(ShowChangedOnly));
        OnPropertyChanged(nameof(ShowFavoritesOnly));
        ApplyFilter();
    }

    public bool ShowAdvanced
    {
        get => _showAdvanced;
        set { if (Set(ref _showAdvanced, value)) ApplyFilter(); }
    }

    public bool HasAdvanced => _all.Any(f => FieldFilter.IsListed(f.Field) && FieldFilter.IsHiddenAsAdvanced(f.Field));

    public string? InfoMessage
    {
        get => _info;
        private set { if (Set(ref _info, value)) OnPropertyChanged(nameof(HasInfo)); }
    }
    public bool HasInfo => _info != null;

    public ICommand OpenUserFileCommand { get; }
    public ICommand OpenUserFolderCommand { get; }
    public ICommand BackupBrokenCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand ClearSearchCommand { get; }

    /// <summary>Nach jedem erfolgreichen Speichern.</summary>
    public event EventHandler<SavedEventArgs>? Saved;

    public SectionViewModel? FindSection(string? name) =>
        name == null ? null : Sections.FirstOrDefault(s =>
            string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(s.Label, name, StringComparison.OrdinalIgnoreCase));

    // ---------------------------------------------------------------- Sprung von außen (--section, --search)

    /// <summary>
    /// Suchtext setzen und alles aus dem Weg räumen, was Treffer verstecken würde. Ändert keine Werte.
    /// Gibt das gemeinte Feld zurück, null wenn es keins oder mehrere gibt.
    /// </summary>
    public FieldViewModel? JumpToSearch(string search, string? section)
    {
        if (HasLoadError) return null;
        search = search.Trim();
        ResetFilters();
        SearchText = search;

        var hits = _all.Where(f => FieldFilter.IsListed(f.Field) && f.Matches(search)).ToList();
        var fields = hits.Select(f => f.Field).ToList();
        var target = FieldJump.Pick(fields, search, FindSection(section)?.Name);
        if (FieldJump.NeedsAdvanced(fields, target)) ShowAdvanced = true;

        var vm = hits.FirstOrDefault(f => f.Field == target);
        Highlight(vm);
        return vm;
    }

    /// <summary>Abschnitt sichtbar machen: Suche und Filter weg, wenn sie ihn verstecken, "Erweitert" an, wenn er nur solche Felder hat.</summary>
    public SectionViewModel? RevealSection(string? name)
    {
        var section = FindSection(name);
        if (section == null || section.HasVisibleFields) return section;
        ResetFilters();
        SearchText = "";
        if (!section.HasVisibleFields) ShowAdvanced = true;
        return section;
    }

    /// <summary>Zurück auf "Alle": Geändert, Favoriten und Abschnitts-Chip.</summary>
    private void ResetFilters()
    {
        ShowAll = true;
        if (Chips.Count > 0) Chips[0].IsSelected = true;
    }

    private void Highlight(FieldViewModel? field)
    {
        _jumpTimer.Stop();
        if (_jumpTarget != null) _jumpTarget.IsJumpTarget = false;
        _jumpTarget = field;
        if (field == null) return;
        field.IsJumpTarget = true;
        _jumpTimer.Start();
    }

    internal string SectionLabel(string name) => Document?.FindSection(name)?.Label ?? name;

    // Für die Karten, von außen nicht sichtbar
    string IFieldHost.SectionLabel(string name) => SectionLabel(name);
    void IFieldHost.OnFieldSaved(FieldViewModel field) => OnFieldSaved(field);
    void IFieldHost.ReloadNow() => ReloadNow();
    void IFieldHost.Info(string message) => Info(message);

    // ---------------------------------------------------------------- Aufbau

    private void Build()
    {
        var byKey = new Dictionary<string, FieldViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Document.Fields)
        {
            var vm = new FieldViewModel(f, this);
            byKey[f.Key] = vm;
            _all.Add(vm);
        }
        foreach (var f in Document.Favorites) Favorites.Add(byKey[f.Key]);
        foreach (var s in Document.Sections.Where(s => !s.Hidden))
        {
            var svm = new SectionViewModel(s, s.Fields.Select(f => byKey[f.Key]));
            if (svm.Count > 0) Sections.Add(svm);
        }

        foreach (var s in Sections) NavItems.Add(new NavItem(s.Label, s.Glyph, s));

        var all = new ChipViewModel("Alle", TotalCount, null) { Selected = OnChip };
        Chips.Add(all);
        foreach (var s in Sections) Chips.Add(new ChipViewModel(s.Label, s.Count, s) { Selected = OnChip });
        _chip = all;
        all.IsSelected = true;
        ApplyFilter();
    }

    private void OnChip(ChipViewModel chip)
    {
        _chip = chip;
        foreach (var c in Chips.Where(c => c != chip)) c.IsSelected = false;
        ApplyFilter();
    }

    public void ToggleFavorite(FieldViewModel field)
    {
        if (!field.CanToggleFavorite) return;

        // Wartet noch ein Klick auf die gesperrte Datei, baut dieser darauf auf
        var keys = _wantedFavorites ?? Favorites.Select(f => f.Key).ToList();
        var adding = keys.RemoveAll(k => string.Equals(k, field.Key, StringComparison.OrdinalIgnoreCase)) == 0;
        if (adding) keys.Add(field.Key);
        _wantedFavorites = keys;

        _favoriteWrite.Start(
            wait => ConfigWriter.SetFavorites(Document, keys, wait),
            () =>
            {
                _wantedFavorites = null;
                RefreshFavoriteViews();
                Info(adding ? $"Favorit gespeichert: {field.Label}" : $"Favorit entfernt: {field.Label}");
            },
            ex =>
            {
                _wantedFavorites = null;
                Log.Warn($"Favorit für {field.Key} nicht gespeichert ({Document.Paths.UserFile}): {ex.Message}");
                Info("Favorit nicht gespeichert: " + ex.Message);
            });
    }

    private void RefreshFavoriteViews()
    {
        var byKey = _all.ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);
        Favorites.Clear();
        foreach (var field in Document.Favorites)
            if (byKey.TryGetValue(field.Key, out var viewModel)) Favorites.Add(viewModel);

        foreach (var field in _all) field.RefreshFavoriteState();
        OnPropertyChanged(nameof(HasFavorites));
        OnPropertyChanged(nameof(FavoriteCount));
        ApplyFilter();
    }

    public void ApplyFilter()
    {
        var filter = new FieldFilter(_search, _view, _showAdvanced);
        foreach (var f in _all) f.IsVisible = filter.IsVisible(f.Field, f.SectionLabel, f.ListLabels);
        var chipSection = _chip?.Section;
        foreach (var s in Sections)
        {
            s.HasVisibleFields = s.Fields.Any(f => f.IsVisible);
            s.IsVisible = (chipSection == null || chipSection == s) && s.HasVisibleFields;
            s.RaiseCounts();
            var chip = Chips.FirstOrDefault(c => c.Section == s);
            if (chip != null)
            {
                chip.IsVisible = s.HasVisibleFields;
                chip.UpdateCount(s.VisibleCount);
            }
        }
        var allChip = Chips.FirstOrDefault(c => c.Section == null);
        if (allChip != null) allChip.UpdateCount(FilteredCount);
        SyncNavItems();
        OnPropertyChanged(nameof(NothingFound));
        OnPropertyChanged(nameof(FilteredCount));
        OnPropertyChanged(nameof(SearchResultLabel));
        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(HasAdvanced));
    }

    private void SyncNavItems()
    {
        var visibleSections = Sections.Where(s => s.HasVisibleFields).ToList();
        for (var i = NavItems.Count - 1; i >= 0; i--)
        {
            if (NavItems[i].Target is not SectionViewModel section || !visibleSections.Contains(section))
                NavItems.RemoveAt(i);
        }

        for (var i = 0; i < visibleSections.Count; i++)
        {
            var section = visibleSections[i];
            var currentIndex = -1;
            for (var j = 0; j < NavItems.Count; j++)
            {
                if (ReferenceEquals(NavItems[j].Target, section))
                {
                    currentIndex = j;
                    break;
                }
            }

            if (currentIndex < 0)
                NavItems.Insert(i, new NavItem(section.Label, section.Glyph, section));
            else if (currentIndex != i)
                NavItems.Move(currentIndex, i);
        }
    }

    // ---------------------------------------------------------------- Speichern / Neu laden

    internal void OnFieldSaved(FieldViewModel field)
    {
        _savedKeys.Add(field.Key);
        OnPropertyChanged(nameof(ChangedCount));
        OnPropertyChanged(nameof(ChangedLabel));
        if (_view == FieldView.Changed) ApplyFilter();
        var restart = _all.Any(f => f.RestartRequired && _savedKeys.Contains(f.Key));
        if (field.RestartRequired) Info($"„{field.Label}“ gilt erst nach einem Neustart der App.");
        Saved?.Invoke(this, new SavedEventArgs(_savedKeys.ToList(), restart) { LastKey = field.Key });
    }

    /// <summary>Sofort neu laden, z. B. wenn eine Liste beim Verschieben schon anders in der Datei stand.</summary>
    internal void ReloadNow()
    {
        _watcher?.CancelPending();
        ReloadFromDisk();
    }

    private void ReloadFromDisk()
    {
        if (_sync is not { } sync) return;
        ReloadResult? result = null;
        _reload.Start(wait => result = sync.Reload(wait), () => ShowReload(result!), ex => ShowReload(new(ReloadOutcome.Failed, ex.Message)));
    }

    private void ShowReload(ReloadResult r)
    {
        if (r.DocumentChanged)
        {
            foreach (var f in _all) f.RefreshFromModel();
            RefreshFavoriteViews();
            RaiseUserFileState();
        }
        var message = r.Outcome switch
        {
            ReloadOutcome.Failed => "Neu laden fehlgeschlagen: " + r.Error,
            ReloadOutcome.Repaired => "Datei ist wieder in Ordnung, neu geladen.",
            ReloadOutcome.ReloadedWithNewKeys => "Datei wurde von außen geändert, neu geladen. Neue Einträge zeigt der Editor nach erneutem Öffnen.",
            ReloadOutcome.Reloaded => "Datei wurde von außen geändert, neu geladen.",
            _ => null,
        };
        if (message != null) Info(message);
    }

    internal void Info(string message)
    {
        InfoMessage = message;
        _infoTimer.Stop();
        _infoTimer.Start();
    }

    public void OpenUserFile() => _userFile.OpenFile();

    /// <summary>User-Datei gesichert oder wiederhergestellt: alle Werte neu, auch angefangene Eingaben.</summary>
    private void ShowReplacedFile()
    {
        foreach (var f in _all) f.LoadFromModel();
        RaiseUserFileState();
        RefreshFavoriteViews();
    }

    private void RaiseUserFileState()
    {
        OnPropertyChanged(nameof(UserFileError));
        OnPropertyChanged(nameof(HasUserFileError));
        OnPropertyChanged(nameof(CanRestoreLastGood));
        OnPropertyChanged(nameof(RestoreLastGoodLabel));
        OnPropertyChanged(nameof(ChangedCount));
        OnPropertyChanged(nameof(ChangedLabel));
        OnPropertyChanged(nameof(Warnings));
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(WarningsTitle));
        OnPropertyChanged(nameof(RootHint));
        OnPropertyChanged(nameof(HasRootHint));
        foreach (var s in Sections) s.RaiseHint();
    }

    /// <summary>Offene Eingaben sofort speichern (Fenster schließt).</summary>
    public void FlushAll()
    {
        foreach (var f in _all) f.FlushPending(wait: true);
        _favoriteWrite.Flush();
    }

    public void Dispose()
    {
        _reload.Cancel();
        _favoriteWrite.Cancel();
        _sync?.Dispose();
        _watcher?.Dispose();
        _infoTimer.Stop();
        _jumpTimer.Stop();
    }
}
