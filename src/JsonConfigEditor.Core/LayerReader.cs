using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonConfigEditor.Core;

/// <summary>Eine Datei, flach: Key "Abschnitt:Key" zu Wert.</summary>
internal sealed class Layer
{
    public readonly Dictionary<string, JsonNode?> Values = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Order = [];
    public readonly Dictionary<string, string> Hints = new(StringComparer.OrdinalIgnoreCase);
    public List<string>? Favorites;
    /// <summary>Descriptor-Favoriten, die beim letzten Speichern der eigenen Favoriten bekannt waren. null = alte Datei ohne Merker.</summary>
    public List<string>? KnownDescriptorFavorites;
    public string? FavoritesWarning;
}

/// <summary>Alles, was ein Lesen der Dateien ergibt. Notes = Hinweise, die das Arbeiten nicht verhindern.</summary>
internal sealed record Layers(Layer Base, Layer Machine, Layer Locked, Layer User, Dictionary<string, string> Comments, List<string> Notes)
{
    /// <summary>Inhalt der User-Datei, null = gibt's nicht.</summary>
    public string? UserText { get; init; }
    public string? UserFileError { get; init; }
    public string? MachineFileError { get; init; }
    /// <summary>.env-Modus: Abschnitt je Key aus "## Name" in der Beispiel- bzw. User-Datei.</summary>
    public Dictionary<string, string> EnvSections { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public bool Contains(string key) =>
        Base.Values.ContainsKey(key) || Machine.Values.ContainsKey(key) || Locked.Values.ContainsKey(key) || User.Values.ContainsKey(key);

    /// <summary>_hinweis eines Abschnitts ("" = oberste Ebene): User vor Machine vor Base.</summary>
    public string? Hint(string section) =>
        User.Hints.GetValueOrDefault(section) ?? Machine.Hints.GetValueOrDefault(section) ?? Base.Hints.GetValueOrDefault(section);
}

/// <summary>Liest Basis-, Machine- und User-Datei. Der einzige Teil des Ladens, der auf die Platte geht.</summary>
internal static class LayerReader
{
    /// <param name="wait">false = bei gesperrter Datei nicht warten, sondern <see cref="FileBusyException"/>. Dann ist nichts gelesen.</param>
    public static Layers Read(ConfigPaths paths, bool wait = true)
    {
        if (paths.IsEnv) return ReadEnv(paths, wait);
        if (!File.Exists(paths.BaseFile))
            throw new ConfigEditorException($"Basisdatei nicht gefunden: {paths.BaseFile}", ExitCodes.BrokenFile);
        var notes = new List<string>();
        var baseText = ReadText(paths.BaseFile, "Basisdatei", notes, wait);
        var baseObj = JsonText.ParseObject(baseText, $"Basisdatei {paths.BaseFile}");
        if (string.IsNullOrWhiteSpace(baseText))
            notes.Add($"Basisdatei {paths.BaseFile} ist leer: es gibt keine Einstellungen zum Anzeigen.");
        var comments = CommentScanner.Scan(baseText);

        var machine = new Layer();
        var locked = new Layer();
        string? machineFileError = null;
        if (paths.MachineFile != null && File.Exists(paths.MachineFile))
        {
            try
            {
                var m = JsonText.ParseObject(ReadText(paths.MachineFile, "Machine-Datei", notes, wait), $"Machine-Datei {paths.MachineFile}");
                if (m["Locked"] is JsonObject l) Flatten(l, "", locked);
                else if (m.ContainsKey("Locked"))
                    notes.Add("Machine-Datei: \"Locked\" muss ein Objekt sein (dieselbe Struktur wie die appsettings.json), die IT-Sperren werden ignoriert.");
                Flatten(m, "", machine, skipTopLevel: "Locked");
                FindShapeConflicts(baseObj, m, "", "Machine-Datei", notes, skipTopLevel: "Locked");
                if (m["Locked"] is JsonObject l2) FindShapeConflicts(baseObj, l2, "", "Machine-Datei (Locked)", notes);
            }
            catch (Exception ex) when ((wait || ex is not FileBusyException) && ex is ConfigEditorException or IOException or UnauthorizedAccessException)
            {
                machineFileError = ex.Message;
            }
        }

        var user = new Layer();
        string? userFileError = null;
        string? userText = null;
        if (File.Exists(paths.UserFile))
        {
            try
            {
                userText = ReadText(paths.UserFile, "User-Datei", notes, wait);
                var userRoot = JsonText.ParseObject(userText, $"User-Datei {paths.UserFile}");
                ReadUserFavorites(userRoot, user);
                Flatten(userRoot, "", user);
                FindShapeConflicts(baseObj, userRoot, "", "User-Datei", notes);
            }
            catch (Exception ex) when ((wait || ex is not FileBusyException) && ex is ConfigEditorException or IOException or UnauthorizedAccessException)
            {
                userFileError = ex.Message;
            }
        }

        var b = new Layer();
        Flatten(baseObj, "", b);
        return new Layers(b, machine, locked, user, comments, notes)
        {
            UserText = userText,
            UserFileError = userFileError,
            MachineFileError = machineFileError,
        };
    }

    /// <summary>
    /// .env-Modus: Beispiel-Datei = Defaults, .env = eigene Werte. Keine Machine-Ebene, keine Favoriten.
    /// Fehlt die Beispiel-Datei, stehen alle Keys nur in der .env (kein Zurücksetzen).
    /// Kaputte .env (doppelte Keys, falsche Zeile) = UserFileError, dann wird nie geschrieben.
    /// </summary>
    private static Layers ReadEnv(ConfigPaths paths, bool wait)
    {
        var notes = new List<string>();
        var comments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var baseLayer = new Layer();
        var kinds = new Dictionary<string, FieldKind>(StringComparer.OrdinalIgnoreCase);

        if (File.Exists(paths.BaseFile))
        {
            var example = EnvFile.Parse(ReadText(paths.BaseFile, "Beispiel-Datei", notes, wait), $"Beispiel-Datei {paths.BaseFile}");
            foreach (var key in example.Order)
            {
                var e = example.Entries[key];
                var kind = EnvFile.DetectKind(key, e.Value);
                kinds[key] = kind;
                baseLayer.Values[key] = EnvFile.ToNode(kind, e.Value);
                baseLayer.Order.Add(key);
                if (e.Description != null) comments[key] = e.Description;
                if (e.Section != null) sections[key] = e.Section;
            }
            if (example.Order.Count == 0)
                notes.Add($"Beispiel-Datei {paths.BaseFile} enthält keine Einträge.");
        }

        var user = new Layer();
        string? userFileError = null;
        string? userText = null;
        if (File.Exists(paths.UserFile))
        {
            try
            {
                userText = ReadText(paths.UserFile, "User-Datei", notes, wait);
                var env = EnvFile.Parse(userText, $"User-Datei {paths.UserFile}");
                foreach (var key in env.Order)
                {
                    var e = env.Entries[key];
                    var kind = kinds.GetValueOrDefault(key, EnvFile.DetectKind(key, e.Value));
                    user.Values[key] = EnvFile.ToNode(kind, e.Value);
                    user.Order.Add(key);
                    if (!comments.ContainsKey(key) && e.Description != null) comments[key] = e.Description;
                    if (!sections.ContainsKey(key) && e.Section != null) sections[key] = e.Section;
                }
            }
            catch (Exception ex) when ((wait || ex is not FileBusyException) && ex is ConfigEditorException or IOException or UnauthorizedAccessException)
            {
                userFileError = ex.Message;
            }
        }

        return new Layers(baseLayer, new Layer(), new Layer(), user, comments, notes)
        {
            UserText = userText,
            UserFileError = userFileError,
            EnvSections = sections,
        };
    }

    private static void ReadUserFavorites(JsonObject root, Layer user)
    {
        if (!root.TryGetPropertyValue(ConfigDocument.EditorMetadataKey, out var metadataNode)) return;
        if (metadataNode is not JsonObject metadata)
        {
            user.FavoritesWarning = $"User-Datei: {ConfigDocument.EditorMetadataKey} muss ein Objekt sein; gespeicherte Favoriten werden ignoriert.";
            return;
        }
        if (metadata["descriptorFavorites"] is JsonArray known)
            user.KnownDescriptorFavorites = known.OfType<JsonValue>()
                .Select(v => v.TryGetValue<string>(out var k) ? k : null).Where(k => !string.IsNullOrWhiteSpace(k)).Cast<string>().ToList();
        if (!metadata.TryGetPropertyValue("favorites", out var favoritesNode)) return;
        if (favoritesNode is not JsonArray favorites)
        {
            user.FavoritesWarning = $"User-Datei: {ConfigDocument.EditorMetadataKey}.favorites muss eine Liste sein; gespeicherte Favoriten werden ignoriert.";
            return;
        }

        user.Favorites = [];
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in favorites)
        {
            if (item is JsonValue value && value.TryGetValue<string>(out var key) &&
                !string.IsNullOrWhiteSpace(key) && seen.Add(key))
            {
                user.Favorites.Add(key);
            }
            else
            {
                user.FavoritesWarning = $"User-Datei: ungültiger Eintrag in {ConfigDocument.EditorMetadataKey}.favorites wurde ignoriert.";
            }
        }
    }

    // ---------------------------------------------------------------- Helfer

    /// <summary>
    /// Meldet, wo eine obere Ebene die Form der Basis ändert: ein Abschnitt wird zu einem einzelnen Wert
    /// (<c>{ "Audio": 5 }</c>) oder ein Wert zu einem Abschnitt. IConfiguration mischt das still, die App liest dann Unsinn.
    /// </summary>
    private static void FindShapeConflicts(JsonObject lower, JsonObject upper, string prefix, string what, List<string> notes, string? skipTopLevel = null)
    {
        foreach (var (name, value) in upper)
        {
            if (name.StartsWith('_')) continue;
            if (prefix.Length == 0 && skipTopLevel != null && string.Equals(name, skipTopLevel, StringComparison.OrdinalIgnoreCase)) continue;
            if (!lower.TryGetPropertyValue(name, out var below) || below is null) continue;
            var key = prefix.Length == 0 ? name : prefix + ":" + name;
            switch (below, value)
            {
                case (JsonObject lo, JsonObject uo):
                    FindShapeConflicts(lo, uo, key, what, notes);
                    break;
                case (JsonObject, _):
                    notes.Add($"{what}: {key} ist in der Basis ein Abschnitt, steht hier {Shape(value)}. Abschnitt erwartet.");
                    break;
                case (JsonValue, JsonObject):
                    notes.Add($"{what}: {key} ist in der Basis ein einzelner Wert, steht hier ein Abschnitt.");
                    break;
            }
        }
    }

    private static string Shape(JsonNode? v) => v switch
    {
        null => "null",
        JsonArray => "eine Liste",
        _ => v.ToJsonString(),
    };

    private static void Flatten(JsonObject obj, string prefix, Layer layer, string? skipTopLevel = null)
    {
        foreach (var (name, value) in obj)
        {
            if (prefix.Length == 0 && skipTopLevel != null && string.Equals(name, skipTopLevel, StringComparison.OrdinalIgnoreCase))
                continue;
            if (name.StartsWith('_'))
            {
                if (name.Equals("_hinweis", StringComparison.OrdinalIgnoreCase) && value is JsonValue h && h.GetValueKind() == JsonValueKind.String)
                    layer.Hints[prefix] = h.GetValue<string>();
                continue;
            }
            var key = prefix.Length == 0 ? name : prefix + ":" + name;
            if (value is JsonObject child)
            {
                Flatten(child, key, layer);
                continue;
            }
            if (layer.Values.TryAdd(key, value)) layer.Order.Add(key);
        }
    }

    private static string ReadText(string path, string what, List<string> notes, bool wait)
    {
        var text = SafeFile.ReadText(path, what, out var wasAnsi, ExitCodes.BrokenFile, wait ? 4 : 1);
        if (wasAnsi)
        {
            notes.Add(what == "User-Datei"
                ? $"{what} war nicht UTF-8 (ANSI/Windows-1252), Umlaute wurden richtig gelesen. Beim nächsten Speichern wird sie als UTF-8 geschrieben."
                : $"{what} ist nicht UTF-8 (ANSI/Windows-1252): {path}. Die App liest sie evtl. mit falschen Umlauten, bitte als UTF-8 speichern.");
            Log.Warn($"{what} nicht UTF-8: {path}");
        }
        return text;
    }
}
