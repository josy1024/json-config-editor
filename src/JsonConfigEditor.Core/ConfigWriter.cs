using System.Text.Json.Nodes;

namespace JsonConfigEditor.Core;

/// <summary>
/// Schreibt Feldwerte, die vom Default abweichen, und persönliche Favoriten in die User-Datei.
/// Die Datei wird jedes Mal frisch gelesen und nur an der Stelle gepatcht: unbekannte Keys,
/// _-Metadaten, Arrays und Reihenfolge bleiben. Kommentare in der User-Datei gehen verloren.
/// </summary>
public static class ConfigWriter
{
    /// <summary>Wird nach jedem erfolgreichen Schreiben gesetzt, damit ein FileSystemWatcher das eigene Schreiben erkennt.</summary>
    public static event Action<string, string>? Written;

    public static void Set(ConfigDocument doc, string key, JsonNode? value) => Set(doc, key, value, wait: true);

    /// <param name="wait">false = nur ein Versuch, bei gesperrter Datei sofort Fehler statt bis zu 2 s zu warten.</param>
    internal static void Set(ConfigDocument doc, string key, JsonNode? value, bool wait)
    {
        var field = doc.Find(key) ?? throw new KeyNotFoundException($"Feld {key} gibt's nicht.");
        EnsureWritable(doc, field);
        if (doc.IsEnv) { SetEnv(doc, field, value, wait); return; }
        if (field.HasOptions)
        {
            // nur Werte aus der Auswahl, und immer in der Schreibweise des Descriptors ("Mic" → "mic")
            value = field.OptionFor(value)?.Value.DeepClone()
                    ?? throw new InvalidOperationException($"{field.Key}: {value?.ToJsonString() ?? "null"} steht nicht in der Auswahl ({string.Join(", ", field.Options.Select(o => o.ValueText))}).");
        }

        var (root, before) = ReadUser(doc, wait);
        var isDefault = field.HasDefault && JsonText.ValuesEqual(value, field.DefaultValue);
        if (isDefault)
            JsonText.RemovePath(root, field.Key);
        else
            JsonText.SetPath(root, field.Key, value?.DeepClone());
        Save(doc, root, before, wait);

        field.HasUser = !isDefault;
        field.UserValue = isDefault ? null : value?.DeepClone();
    }

    /// <summary>Key aus der User-Datei nehmen, dann gilt wieder der Wert darunter.</summary>
    public static void Reset(ConfigDocument doc, string key) => Reset(doc, key, wait: true);

    internal static void Reset(ConfigDocument doc, string key, bool wait)
    {
        var field = doc.Find(key) ?? throw new KeyNotFoundException($"Feld {key} gibt's nicht.");
        EnsureWritable(doc, field);
        if (doc.IsEnv) { ResetEnv(doc, field, wait); return; }
        var (root, before) = ReadUser(doc, wait);
        if (JsonText.RemovePath(root, field.Key)) Save(doc, root, before, wait);
        field.HasUser = false;
        field.UserValue = null;
    }

    /// <summary>
    /// Eintrag einer Liste verschieben. Geschrieben wird immer die ganze wirksame Liste, jeder Eintrag unverändert.
    /// Die User-Datei wird vorher frisch gelesen; <paramref name="item"/> ist der Eintrag, wie ihn der User gesehen hat.
    /// </summary>
    /// <exception cref="ListChangedException">Die Liste hat sich inzwischen geändert und der Eintrag ist nicht mehr eindeutig zu finden.</exception>
    public static void MoveItem(ConfigDocument doc, string key, int index, JsonNode? item, int delta) =>
        MoveItem(doc, key, index, item, delta, wait: true);

    internal static void MoveItem(ConfigDocument doc, string key, int index, JsonNode? item, int delta, bool wait)
    {
        var field = doc.Find(key) ?? throw new KeyNotFoundException($"Feld {key} gibt's nicht.");
        EnsureWritable(doc, field, list: true);

        var (root, before) = ReadUser(doc, wait);
        // frischer User-Stand: die App schreibt die Liste auch selbst (neues Mikro, LastSeen)
        var hasUser = JsonText.HasPath(root, field.Key);
        field.HasUser = hasUser;
        field.UserValue = hasUser ? JsonText.GetPath(root, field.Key)?.DeepClone() : null;

        var list = field.EffectiveList ?? throw new ListChangedException(key);
        var from = ConfigList.Locate(list, item, field.ItemLabel, index);
        if (from < 0) throw new ListChangedException(key);
        var to = from + delta;
        if (to < 0 || to >= list.Count) return;

        var node = list[from];
        list.RemoveAt(from);
        list.Insert(to, node);

        var isDefault = field.DefaultList is { } d && JsonText.ValuesEqual(list, d);
        if (isDefault) JsonText.RemovePath(root, field.Key);
        else JsonText.SetPath(root, field.Key, list.DeepClone());
        Save(doc, root, before, wait);

        field.HasUser = !isDefault;
        field.UserValue = isDefault ? null : list;
    }

    /// <summary>Schreibt die persönlichen Favoriten als Metadaten in die User-Datei.</summary>
    public static void SetFavorites(ConfigDocument doc, IEnumerable<string> keys) => SetFavorites(doc, keys, wait: true);

    internal static void SetFavorites(ConfigDocument doc, IEnumerable<string> keys, bool wait)
    {
        if (doc.IsEnv) throw new InvalidOperationException("Favoriten gibt es im .env-Modus nicht (keine Metadaten in der .env).");
        if (doc.ReadOnly) throw new InvalidOperationException("Nur Ansicht: " + (doc.WriteBlockedReason ?? "--readonly"));
        if (doc.UserFileError != null)
            throw new ConfigEditorException($"User-Datei ist kaputt, es wird nichts geschrieben: {doc.UserFileError}", ExitCodes.BrokenFile);

        var favorites = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Favoriten-Keys dürfen nicht leer sein.", nameof(keys));
            if (doc.Find(key) == null) throw new KeyNotFoundException($"Favoriten-Feld {key} gibt's nicht.");
            if (seen.Add(key)) favorites.Add(key);
        }

        var (root, before) = ReadUser(doc, wait);
        // _jsonConfigEditor gehört dem Editor: ist es kaputt (von Hand "favorites": "x" o. ä.), wird es ersetzt.
        // Beim Lesen wurde es schon mit Hinweis ignoriert, hier also kein Grund, das Speichern scheitern zu lassen.
        if (!root.TryGetPropertyValue(ConfigDocument.EditorMetadataKey, out var metadataNode) || metadataNode is not JsonObject metadata)
        {
            if (metadataNode != null) Log.Warn($"{ConfigDocument.EditorMetadataKey} in {doc.Paths.UserFile} war kein Objekt, wird ersetzt");
            metadata = JsonText.NewObject();
            root[ConfigDocument.EditorMetadataKey] = metadata;
        }

        var array = new JsonArray();
        foreach (var key in favorites) array.Add(JsonValue.Create(key));
        metadata["favorites"] = array;
        // Merker: diese App-Favoriten waren schon da. Kommt später einer dazu, taucht er auch bei eigener Liste auf.
        var known = new JsonArray();
        foreach (var key in doc.Descriptor?.Favorites ?? []) known.Add(JsonValue.Create(key));
        metadata["descriptorFavorites"] = known;
        Save(doc, root, before, wait);
        doc.SetFavorites(favorites);
    }

    /// <summary>Kaputte User-Datei wegsichern (.kaputt-Datum) und mit leerer Datei neu beginnen.</summary>
    public static string BackupBrokenUserFile(ConfigDocument doc)
    {
        var path = doc.Paths.UserFile;
        var backup = $"{path}.kaputt-{DateTime.Now:yyyyMMdd-HHmmss}";
        File.Move(path, backup);
        doc.Reload();
        return backup;
    }

    /// <summary>
    /// Gibt es einen gültigen letzten Stand (<see cref="ConfigDocument.LastGoodFile"/>)? Dann dessen Zeitpunkt.
    /// Die .bak wird nur aus einer Datei geschrieben, die sich gerade fehlerfrei lesen ließ.
    /// </summary>
    public static DateTime? LastGoodTime(ConfigDocument doc)
    {
        var bak = doc.LastGoodFile;
        try
        {
            if (!File.Exists(bak)) return null;
            if (doc.IsEnv) EnvFile.Parse(SafeFile.ReadText(bak, "Sicherung"), $"Sicherung {bak}");
            else JsonText.ParseObject(SafeFile.ReadText(bak, "Sicherung"), bak);
            return File.GetLastWriteTime(bak);
        }
        catch (Exception ex) when (ex is ConfigEditorException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Kaputte User-Datei wegsichern (.kaputt-Datum) und den letzten gültigen Stand zurückholen.
    /// Die eigenen Werte bleiben so bis auf die letzte Änderung erhalten.
    /// </summary>
    /// <returns>Pfad der weggesicherten kaputten Datei, null wenn keine da war.</returns>
    public static string? RestoreLastGood(ConfigDocument doc)
    {
        if (doc.ReadOnly) throw new InvalidOperationException("Nur Ansicht: " + (doc.WriteBlockedReason ?? "--readonly"));
        var bak = doc.LastGoodFile;
        var text = SafeFile.ReadText(bak, "Sicherung");
        if (doc.IsEnv) EnvFile.Parse(text, $"Sicherung {bak}");
        else JsonText.ParseObject(text, $"Sicherung {bak}"); // nur zurückholen, was auch gültig ist

        var path = doc.Paths.UserFile;
        string? broken = null;
        if (File.Exists(path))
        {
            broken = $"{path}.kaputt-{DateTime.Now:yyyyMMdd-HHmmss}";
            File.Move(path, broken);
        }
        AtomicFile.WriteAllText(path, text);
        Written?.Invoke(path, text);
        doc.Reload();
        Log.Info($"User-Datei aus {bak} wiederhergestellt" + (broken != null ? $", kaputte Fassung: {broken}" : ""));
        return broken;
    }

    // ---------------------------------------------------------------- .env-Modus

    /// <summary>.env: Wert setzen und die Datei vollständig schreiben (nie sparse, ein Skript liest nur diese Datei).</summary>
    private static void SetEnv(ConfigDocument doc, ConfigField field, JsonNode? value, bool wait)
    {
        WriteEnv(doc, field, EnvFile.FromNode(value), wait);
        field.HasUser = true;
        field.UserValue = value?.DeepClone();
    }

    /// <summary>.env: Zurücksetzen schreibt den Default-Wert aus der Beispiel-Datei zurück, der Key bleibt stehen.</summary>
    private static void ResetEnv(ConfigDocument doc, ConfigField field, bool wait)
    {
        if (!field.HasBase)
            throw new InvalidOperationException($"{field.Key} steht nur in der .env, es gibt keinen Standard zum Zurücksetzen.");
        WriteEnv(doc, field, EnvFile.FromNode(field.BaseValue), wait);
        field.HasUser = true;
        field.UserValue = field.BaseValue?.DeepClone();
    }

    /// <summary>
    /// Beispiel- und User-Datei frisch lesen, vollständig zusammenführen und atomar schreiben (.bak wie bei JSON).
    /// Was ein Skript oder der User inzwischen in die .env geschrieben hat, bleibt erhalten.
    /// </summary>
    private static void WriteEnv(ConfigDocument doc, ConfigField field, string rawValue, bool wait)
    {
        var attempts = wait ? 10 : 1;
        var path = doc.Paths.UserFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        EnvDocument? example = null;
        if (File.Exists(doc.Paths.BaseFile))
            example = EnvFile.Parse(
                SafeFile.ReadText(doc.Paths.BaseFile, "Beispiel-Datei", out _, ExitCodes.BrokenFile, wait ? 4 : 1),
                $"Beispiel-Datei {doc.Paths.BaseFile}");

        string? before = null;
        EnvDocument? user = null;
        if (File.Exists(path))
        {
            before = SafeFile.ReadText(path, "User-Datei", out _, ExitCodes.BrokenFile, wait ? 4 : 1);
            user = EnvFile.Parse(before, $"User-Datei {path}");
        }

        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [field.Key] = rawValue };
        var text = EnvFile.RenderMerged(example, user, overrides, EnvFile.NewlineOf(before));
        if (!string.IsNullOrWhiteSpace(before) && before != text)
        {
            try { AtomicFile.WriteAllText(doc.LastGoodFile, before, attempts); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"Sicherung {doc.LastGoodFile} nicht geschrieben: {ex.Message}");
            }
        }
        AtomicFile.WriteAllText(path, text, attempts);
        doc.OnUserFileSaved(before, text);
        Written?.Invoke(path, text);
    }

    private static void EnsureWritable(ConfigDocument doc, ConfigField field, bool list = false)
    {
        if (doc.WriteBlockedReason != null) throw new InvalidOperationException("Nur Ansicht: " + doc.WriteBlockedReason);
        if (doc.ReadOnly) throw new InvalidOperationException("Editor läuft read-only.");
        if (field.IsLocked) throw new FieldLockedException(field.Key);
        if (field.ReadOnly) throw new InvalidOperationException($"{field.Key} ist read-only.");
        if (list)
        {
            if (field.Kind != FieldKind.Array) throw new InvalidOperationException($"{field.Key} ist keine Liste.");
            if (!field.ListReorder) throw new InvalidOperationException($"{field.Key}: Reihenfolge ist fest (list.reorder = false).");
        }
        else if (field.Kind is FieldKind.Array or FieldKind.Object)
            throw new InvalidOperationException($"{field.Key}: Listen und Objekte bitte im Texteditor bearbeiten.");
        if (doc.UserFileError != null)
            throw new ConfigEditorException($"User-Datei ist kaputt, es wird nichts geschrieben: {doc.UserFileError}", ExitCodes.BrokenFile);
    }

    /// <summary>User-Datei frisch von Platte: was die App inzwischen reingeschrieben hat, bleibt. Text = Stand vorher (gültig), null wenn neu.</summary>
    private static (JsonObject Root, string? Text) ReadUser(ConfigDocument doc, bool wait)
    {
        var path = doc.Paths.UserFile;
        if (!File.Exists(path)) return (JsonText.NewObject(), null);
        var text = SafeFile.ReadText(path, "User-Datei", out _, ExitCodes.BrokenFile, wait ? 4 : 1);
        return (JsonText.ParseObject(text, $"User-Datei {path}"), text);
    }

    private static void Save(ConfigDocument doc, JsonObject root, string? before, bool wait)
    {
        var attempts = wait ? 10 : 1;
        var path = doc.Paths.UserFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var text = JsonText.Serialize(root);
        if (!string.IsNullOrWhiteSpace(before) && before != text)
        {
            // letzter gültiger Stand, für "Wiederherstellen", falls die Datei später kaputtgeht (Handarbeit, halbes Schreiben der App)
            try { AtomicFile.WriteAllText(doc.LastGoodFile, before, attempts); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"Sicherung {doc.LastGoodFile} nicht geschrieben: {ex.Message}"); // Speichern selbst soll daran nicht scheitern
            }
        }
        AtomicFile.WriteAllText(path, text, attempts);
        doc.OnUserFileSaved(before, text);
        Written?.Invoke(path, text);
    }
}

/// <summary>Liste wurde inzwischen von außen geändert, es wurde nichts verschoben.</summary>
public sealed class ListChangedException(string key)
    : InvalidOperationException($"{key}: Liste wurde inzwischen geändert, bitte nochmal.")
{
    public string Key { get; } = key;
}

public sealed class FieldLockedException(string key)
    : InvalidOperationException($"{key} ist von der IT gesperrt.")
{
    public string Key { get; } = key;
}
