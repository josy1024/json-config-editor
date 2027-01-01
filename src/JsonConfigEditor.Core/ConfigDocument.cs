namespace JsonConfigEditor.Core;

/// <summary>
/// Alle Ebenen geladen und zu Feldern zusammengeführt: Base &lt; Machine &lt; User &lt; Machine:Locked.
/// Hält den Zustand. Gelesen wird in <see cref="LayerReader"/>, Typ und Label kommen aus <see cref="FieldDetector"/>.
/// Geschrieben wird nur über <see cref="ConfigWriter"/> in die User-Datei.
/// </summary>
public sealed class ConfigDocument
{
    internal const string EditorMetadataKey = "_jsonConfigEditor";

    public ConfigEditorOptions Options { get; }
    public ConfigPaths Paths { get; }
    public EditorDescriptor? Descriptor { get; }

    public string Title { get; private set; } = "Einstellungen";
    public IReadOnlyList<ConfigSection> Sections => _sections;
    public IReadOnlyList<ConfigField> Fields => _fields;
    public IReadOnlyList<ConfigField> Favorites => _favorites;
    /// <summary>Hinweise zu Descriptor und Dateien, die das Arbeiten nicht verhindern.</summary>
    public IReadOnlyList<string> Warnings { get; private set; } = [];
    /// <summary>User-Datei kaputt: dann wird nie geschrieben.</summary>
    public string? UserFileError { get; private set; }
    public string? MachineFileError { get; private set; }
    /// <summary>_hinweis auf oberster Ebene.</summary>
    public string? RootHint { get; private set; }

    /// <summary>User-Datei kann nicht geschrieben werden (Ordner gesperrt, schreibgeschützt …), siehe <see cref="CheckWritable"/>.</summary>
    public string? WriteBlockedReason { get; private set; }

    public bool ReadOnly => Options.ReadOnly || WriteBlockedReason != null;

    /// <summary>.env-Modus: Defaults aus .example.env/.env.example, geschrieben wird die vollständige .env, keine Favoriten.</summary>
    public bool IsEnv => Paths.IsEnv;

    /// <summary>
    /// Beim Speichern stand in der User-Datei etwas, das hier noch nicht geladen ist (die App hat gerade geschrieben).
    /// Die Datei stimmt, die Felder sind veraltet, bis <see cref="Reload"/> läuft.
    /// </summary>
    public bool HasUnseenChanges { get; private set; }

    /// <summary>User-Datei, wie sie zuletzt geladen oder selbst geschrieben wurde. null = gab's nicht.</summary>
    private string? _seenUserText;

    /// <summary>Nach dem Speichern. <paramref name="before"/> = Stand auf der Platte direkt davor.</summary>
    internal void OnUserFileSaved(string? before, string text)
    {
        if (before != _seenUserText) HasUnseenChanges = true;
        _seenUserText = text;
    }

    private readonly List<ConfigSection> _sections = [];
    private readonly List<ConfigField> _fields = [];
    private readonly List<ConfigField> _favorites = [];
    /// <summary>Hinweise nur aus dem Descriptor. Er wird nicht neu gelesen, sie gelten bis zum Schließen.</summary>
    private readonly List<string> _descriptorWarnings = [];
    private readonly Dictionary<string, ConfigField> _byKey = new(StringComparer.OrdinalIgnoreCase);

    private ConfigDocument(ConfigEditorOptions options, ConfigPaths paths, EditorDescriptor? descriptor)
    {
        Options = options;
        Paths = paths;
        Descriptor = descriptor;
    }

    /// <summary>Lädt alles. Wirft <see cref="ConfigEditorException"/> bei fehlender/kaputter Basisdatei oder falschen Parametern.</summary>
    public static ConfigDocument Load(ConfigEditorOptions options)
    {
        var (paths, descriptor) = ConfigPaths.Resolve(options);
        var doc = new ConfigDocument(options, paths, descriptor);
        doc.Build();
        return doc;
    }

    public ConfigField? Find(string key) => _byKey.GetValueOrDefault(key);

    public ConfigSection? FindSection(string name) =>
        _sections.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(s.Label, name, StringComparison.OrdinalIgnoreCase));

    // ---------------------------------------------------------------- Laden

    private Layers ReadLayers(bool wait = true)
    {
        var layers = LayerReader.Read(Paths, wait);
        _seenUserText = layers.UserText;
        UserFileError = layers.UserFileError;
        MachineFileError = layers.MachineFileError;
        return layers;
    }

    private void Build()
    {
        var layers = ReadLayers();
        var d = Descriptor;
        if (d != null) _descriptorWarnings.AddRange(d.Warnings);

        Title = d?.App?.Title ?? (Paths.AppName != null ? $"{Paths.AppName} Einstellungen" : "Einstellungen");
        if (d != null && d.FormatVersion > 1)
            _descriptorWarnings.Add($"Descriptor hat formatVersion {d.FormatVersion}, dieser Editor kennt 1. Neuere Attribute werden ignoriert.");
        if (d?.Extra is { Count: > 0 } extraRoot)
            _descriptorWarnings.Add($"Descriptor: unbekannte Einträge {string.Join(", ", extraRoot.Keys)}");

        // Reihenfolge: Base, dann Descriptor-Felder, dann was nur in Machine/Locked/User steht
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddKeys(IEnumerable<string> ks) { foreach (var k in ks) if (seen.Add(k)) keys.Add(k); }
        AddKeys(layers.Base.Order);
        if (d != null) AddKeys(d.Fields.Keys);
        AddKeys(layers.Machine.Order);
        AddKeys(layers.Locked.Order);
        AddKeys(layers.User.Order);

        var sections = new Dictionary<string, ConfigSection>(StringComparer.OrdinalIgnoreCase);
        var appearance = 0;
        ConfigSection SectionFor(string name)
        {
            if (sections.TryGetValue(name, out var s)) return s;
            s = new ConfigSection { Name = name };
            s.Label = name switch
            {
                ConfigSection.GeneralName => "Allgemein",
                ConfigSection.OtherName => "Sonstige",
                _ => name,
            };
            s.Order = name switch
            {
                ConfigSection.GeneralName => -1,
                ConfigSection.OtherName => int.MaxValue,
                _ => 1000 + appearance++,
            };
            s.Description = layers.Comments.GetValueOrDefault(name);
            if (d != null && d.Sections.TryGetValue(name, out var sd))
            {
                s.Label = sd.Label ?? s.Label;
                s.Order = sd.Order ?? s.Order;
                s.Icon = sd.Icon;
                s.Description = sd.Description ?? s.Description;
                s.Hidden = sd.Hidden ?? false;
            }
            sections[name] = s;
            return s;
        }

        foreach (var key in keys)
        {
            var inBase = layers.Base.Values.ContainsKey(key);
            var fd = d?.Fields.GetValueOrDefault(key);
            var top = key.Contains(':') ? key[..key.IndexOf(':')] : ConfigSection.GeneralName;
            var sectionName = IsEnv
                ? inBase ? layers.EnvSections.GetValueOrDefault(key, ConfigSection.GeneralName) : ConfigSection.OtherName
                : inBase || fd != null ? top : ConfigSection.OtherName;

            var field = new ConfigField { Key = key, Section = sectionName, InBase = inBase };
            SetValues(field, layers);
            var sample = field.HasBase ? field.BaseValue : field.EffectiveValue;
            field.Kind = FieldDetector.Detect(key, sample);
            if (key.EndsWith("File", StringComparison.OrdinalIgnoreCase)) field.PathKind = PathKind.File;
            field.Label = IsEnv ? key : FieldDetector.MakeLabel(key, sectionName);
            field.Description = layers.Comments.GetValueOrDefault(key);
            if (fd != null) DescriptorApplier.Apply(field, fd, _descriptorWarnings);
            if (field.Kind == FieldKind.Object) continue;

            var section = SectionFor(sectionName);
            section.Fields.Add(field);
            _fields.Add(field);
            _byKey[key] = field;
        }

        // Abschnitte aus dem Descriptor oder mit _hinweis, die (noch) keine Felder haben, braucht keiner
        _sections.AddRange(sections.Values.OrderBy(s => s.Order).ThenBy(s => s.Label, StringComparer.CurrentCultureIgnoreCase));

        if (d != null)
        {
            foreach (var s in d.Sections.Keys.Where(k => !sections.ContainsKey(k)))
                _descriptorWarnings.Add($"Descriptor: Abschnitt {s} gibt's nicht.");
        }
        ApplyNotesAndFavorites(layers);
    }

    /// <summary>
    /// Favoriten, _hinweis und Hinweise aus den Dateien. Beim Öffnen und beim Neuladen derselbe Weg,
    /// damit nach einer Änderung von außen dasselbe dasteht wie nach neuem Öffnen.
    /// </summary>
    private void ApplyNotesAndFavorites(Layers layers)
    {
        var warnings = new List<string>();
        if (layers.User.FavoritesWarning is { } favoritesWarning) warnings.Add(favoritesWarning);
        warnings.AddRange(layers.Notes);
        if (MachineFileError != null) warnings.Add($"Machine-Datei wird ignoriert: {MachineFileError}");
        foreach (var k in Descriptor?.Fields.Keys.Where(k => !layers.Contains(k)) ?? [])
            warnings.Add($"Descriptor: Feld {k} gibt's in keiner Config-Datei.");

        RootHint = layers.Hint("");
        foreach (var s in _sections) s.Hint = layers.Hint(s.Name);

        var favorites = FavoriteMerge.Effective(layers.User.Favorites, layers.User.KnownDescriptorFavorites, Descriptor?.Favorites ?? []);
        foreach (var key in favorites)
        {
            if (!_byKey.TryGetValue(key, out var f))
                warnings.Add($"{(layers.User.Favorites != null ? "User-Datei" : "Descriptor")}: Favorit {key} gibt's nicht.");
            else if (f.Hidden || f.Advanced)
                warnings.Add($"Favorit {key} ist hidden/advanced, Favorit gewinnt.");
        }
        SetFavorites(favorites);

        Warnings = [.. warnings, .. _descriptorWarnings];
    }

    /// <summary>
    /// Dateien neu lesen (z. B. nach externer Änderung) und Werte der bekannten Felder, Favoriten und Hinweise aktualisieren.
    /// Neue Keys tauchen erst nach neuem Öffnen auf.
    /// </summary>
    /// <returns>true, wenn sich die Menge der Keys geändert hat.</returns>
    public bool Reload() => Reload(wait: true);

    /// <param name="wait">false = bei gesperrter Datei sofort <see cref="FileBusyException"/>, das Dokument bleibt dann unverändert.</param>
    internal bool Reload(bool wait)
    {
        var layers = ReadLayers(wait);
        HasUnseenChanges = false;
        foreach (var f in _fields) SetValues(f, layers);
        ApplyNotesAndFavorites(layers);
        var all = layers.Base.Order.Concat(layers.Machine.Order).Concat(layers.Locked.Order).Concat(layers.User.Order);
        return all.Any(k => !_byKey.ContainsKey(k));
    }

    internal void SetFavorites(IEnumerable<string> keys)
    {
        _favorites.Clear();
        foreach (var field in _fields) field.IsFavorite = false;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            if (seen.Add(key) && _byKey.TryGetValue(key, out var field))
            {
                field.IsFavorite = true;
                _favorites.Add(field);
            }
        }
    }

    private static void SetValues(ConfigField f, Layers l)
    {
        f.HasBase = l.Base.Values.TryGetValue(f.Key, out var b);
        f.BaseValue = b?.DeepClone();
        f.HasMachine = l.Machine.Values.TryGetValue(f.Key, out var m);
        f.MachineValue = m?.DeepClone();
        f.HasLocked = l.Locked.Values.TryGetValue(f.Key, out var lk);
        f.LockedValue = lk?.DeepClone();
        f.HasUser = l.User.Values.TryGetValue(f.Key, out var u);
        f.UserValue = u?.DeepClone();
    }

    /// <summary>
    /// Prüft, ob die User-Datei geschrieben werden kann. Wenn nicht: <see cref="WriteBlockedReason"/> gesetzt,
    /// Dokument ist dann read-only. Nicht in <see cref="Load"/>, weil es den Ordner anlegt (bei --validate unerwünscht).
    /// </summary>
    public void CheckWritable()
    {
        WriteBlockedReason = Options.ReadOnly ? null : SafeFile.CheckWritable(Paths.UserFile);
        if (!ReadOnly) AtomicFile.CleanupStale(Paths.UserFile);
    }

    /// <summary>Letzter gültiger Stand der User-Datei, den der Editor vor seinem letzten Speichern weggelegt hat.</summary>
    public string LastGoodFile => Paths.UserFile + ".bak";
}
