using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace JsonConfigEditor.Core;

/// <summary>Ein Eintrag einer .env-Datei: Key, roher Wert (ohne Anführungszeichen) und seine Schreibweise.</summary>
internal sealed class EnvEntry
{
    public required string Key { get; init; }
    public required string Value { get; set; }
    public bool Export { get; init; }
    /// <summary>Anführungszeichen um den Wert ('"' oder '\''), null = ohne.</summary>
    public char? Quote { get; init; }
    /// <summary>Kommentar hinter dem Wert, ohne '#', sonst null.</summary>
    public string? InlineComment { get; init; }
    /// <summary>Abschnitt aus "## Name" / "# section: Name", sonst null (Allgemein).</summary>
    public string? Section { get; init; }
    /// <summary>Kommentare ohne Leerzeile direkt über dem Key. Ein Kopfblock mit Leerzeile danach zählt nicht.</summary>
    public string? Description { get; set; }

    public string Render(string value)
    {
        var v = FormatValue(value, Quote);
        var line = (Export ? "export " : "") + Key + "=" + v;
        if (!string.IsNullOrEmpty(InlineComment)) line += " # " + InlineComment;
        return line;
    }

    private static string FormatValue(string value, char? quote)
    {
        if (quote == '\'')
            return "'" + value.Replace("'", "") + "'";
        // Anführungszeichen, wenn der Wert sonst anders gelesen würde (Leerzeichen, #, Rand-Leerzeichen)
        if (quote == '"' || value.Length != value.Trim().Length || value.Contains(' ') || value.Contains('#'))
            return "\"" + value.Replace("\"", "\\\"") + "\""; // Backslash bleibt einfach: Windows-Pfade
        return value;
    }
}

/// <summary>
/// Eine .env-Datei als Zeilen: Rohzeilen (Kommentare, Leerzeilen, Kopfblock) bleiben erhalten,
/// Einträge lassen sich mit neuem Wert rendern. Kein JSON, keine Metadaten-Keys.
/// </summary>
internal sealed class EnvDocument
{
    /// <summary>Zeilen in Dateireihenfolge: string = roh, EnvEntry = Eintrag.</summary>
    public List<object> Lines { get; } = [];
    public Dictionary<string, EnvEntry> Entries { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Order { get; } = [];

    public string Render(Func<EnvEntry, string> valueOf, string newline) =>
        string.Join(newline, Lines.Select(l => l is EnvEntry e ? e.Render(valueOf(e)) : (string)l)) + newline;
}

public static partial class EnvFile
{
    public const string UserFileName = ".env";
    public const string ExampleFileName = ".example.env";
    public const string ExampleFileNameAlt = ".env.example";

    public static bool IsEnvFileName(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var name = Path.GetFileName(path);
        return name.Equals(UserFileName, StringComparison.OrdinalIgnoreCase)
            || IsExampleFileName(path);
    }

    public static bool IsExampleFileName(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var name = Path.GetFileName(path);
        return name.Equals(ExampleFileName, StringComparison.OrdinalIgnoreCase)
            || name.Equals(ExampleFileNameAlt, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Beispiel-Datei neben einer .env: .example.env gewinnt, sonst .env.example, sonst der .example.env-Pfad (fehlt dann).</summary>
    public static string ExampleBeside(string userFile)
    {
        var dir = Path.GetDirectoryName(userFile)!;
        var first = Path.Combine(dir, ExampleFileName);
        if (File.Exists(first)) return first;
        var alt = Path.Combine(dir, ExampleFileNameAlt);
        return File.Exists(alt) ? alt : first;
    }

    /// <summary>
    /// .env-Text lesen. Doppelte Keys und Zeilen, die weder Kommentar noch KEY=Wert sind,
    /// sind ein Fehler (Exit 2), nichts wird still überschrieben oder weggeworfen.
    /// </summary>
    internal static EnvDocument Parse(string text, string what)
    {
        var doc = new EnvDocument();
        var pending = new List<string>(); // Kommentare direkt über dem nächsten Key
        string? section = null;
        var lineNo = 0;
        foreach (var rawLine in SplitLines(text))
        {
            lineNo++;
            var line = rawLine.TrimEnd();
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                pending.Clear(); // Leerzeile trennt Kopfblock von Beschreibung
                doc.Lines.Add("");
                continue;
            }
            if (trimmed.StartsWith('#'))
            {
                if (SectionMarker().Match(trimmed) is { Success: true } sm)
                {
                    section = (sm.Groups[1].Success ? sm.Groups[1].Value : sm.Groups[2].Value).Trim();
                    pending.Clear();
                }
                else
                {
                    pending.Add(trimmed[1..].Trim());
                }
                doc.Lines.Add(line);
                continue;
            }

            var m = EntryLine().Match(trimmed);
            if (!m.Success)
                throw new ConfigEditorException(
                    $"{what}: Zeile {lineNo} ist kein KEY=Wert und kein Kommentar. Bitte im Texteditor prüfen.",
                    ExitCodes.BrokenFile);
            var key = m.Groups[2].Value;
            if (doc.Entries.ContainsKey(key))
                throw new ConfigEditorException(
                    $"{what}: Key {key} steht doppelt (Zeile {lineNo}). Bitte einen davon löschen.",
                    ExitCodes.BrokenFile);
            var (value, quote, inline) = ParseValue(m.Groups[3].Value);
            var entry = new EnvEntry
            {
                Key = key,
                Value = value,
                Export = m.Groups[1].Success,
                Quote = quote,
                InlineComment = inline,
                Section = section,
                Description = pending.Count > 0 ? string.Join(Environment.NewLine, pending).Trim() : null,
            };
            if (string.IsNullOrWhiteSpace(entry.Description)) entry.Description = null;
            pending.Clear();
            doc.Entries[key] = entry;
            doc.Order.Add(key);
            doc.Lines.Add(entry);
        }
        // Leerzeilen am Ende nicht mitschleppen, Render hängt genau ein Zeilenende an
        while (doc.Lines.Count > 0 && doc.Lines[^1] is string s && s.Length == 0)
            doc.Lines.RemoveAt(doc.Lines.Count - 1);
        return doc;
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        // Letztes Zeilenende erzeugt keine zusätzliche Leerzeile
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var count = lines.Length;
        if (count > 0 && lines[^1].Length == 0) count--;
        for (var i = 0; i < count; i++) yield return lines[i];
    }

    private static (string Value, char? Quote, string? InlineComment) ParseValue(string rest)
    {
        rest = rest.Trim();
        if (rest.Length >= 2 && (rest[0] == '"' || rest[0] == '\''))
        {
            var q = rest[0];
            var end = -1;
            for (var i = 1; i < rest.Length; i++)
            {
                if (q == '"' && rest[i] == '\\') { i++; continue; }
                if (rest[i] == q) { end = i; break; }
            }
            if (end > 0)
            {
                var inner = rest[1..end];
                if (q == '"') inner = inner.Replace("\\\"", "\"").Replace("\\\\", "\\");
                var tail = rest[(end + 1)..].Trim();
                var inline = tail.StartsWith('#') ? tail[1..].Trim() : null;
                return (inner, q, string.IsNullOrEmpty(inline) ? null : inline);
            }
        }
        var hash = rest.IndexOf(" #", StringComparison.Ordinal);
        if (hash >= 0)
        {
            var inline = rest[(hash + 2)..].Trim();
            return (rest[..hash].Trim(), null, string.IsNullOrEmpty(inline) ? null : inline);
        }
        return (rest, null, null);
    }

    // ---------------------------------------------------------------- Typen

    /// <summary>Feldart aus dem Default-Wert der Beispiel-Datei.</summary>
    public static FieldKind DetectKind(string key, string raw)
    {
        var v = raw.Trim();
        if (v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("false", StringComparison.OrdinalIgnoreCase))
            return FieldKind.Bool;
        if (IntValue().IsMatch(v)) return FieldKind.Int;
        if (NumberValue().IsMatch(v)) return FieldKind.Number;
        if (v.Length == 0) return FieldDetector.LooksLikePathKey(key) ? FieldKind.Path : FieldKind.String;
        return FieldDetector.LooksLikePath(key, v) ? FieldKind.Path : FieldKind.String;
    }

    /// <summary>Roher .env-Wert als Knoten der Feldart. Passt er nicht zur Art, bleibt er Text (Validierung meldet das).</summary>
    public static JsonNode ToNode(FieldKind kind, string raw)
    {
        var v = raw.Trim();
        switch (kind)
        {
            case FieldKind.Bool when bool.TryParse(v, out var b):
                return JsonValue.Create(b);
            case FieldKind.Int when long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l):
                return JsonValue.Create(l);
            case FieldKind.Number when double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d):
                return d == Math.Floor(d) && Math.Abs(d) < 1e15 ? JsonValue.Create((long)d) : JsonValue.Create(d);
            default:
                return JsonValue.Create(raw);
        }
    }

    /// <summary>Knoten zurück in den rohen .env-Wert. Zahlen immer mit Punkt, Bool klein.</summary>
    public static string FromNode(JsonNode? value) => value switch
    {
        null => "",
        JsonValue v when v.TryGetValue<bool>(out var b) => b ? "true" : "false",
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => value.ToJsonString(),
    };

    /// <summary>
    /// Vollständige .env rendern: Reihenfolge und Kommentare aus der Beispiel-Datei,
    /// Werte aus der User-Datei gewinnen, neue Beispiel-Keys kommen dazu,
    /// Keys nur in der User-Datei bleiben am Ende erhalten. Ohne Beispiel gilt die User-Datei selbst als Vorlage.
    /// </summary>
    internal static string RenderMerged(EnvDocument? example, EnvDocument? user,
        IReadOnlyDictionary<string, string> overrides, string newline)
    {
        string ValueFor(string key, string fallback) =>
            overrides.TryGetValue(key, out var o) ? o
            : user != null && user.Entries.TryGetValue(key, out var ue) ? ue.Value
            : fallback;

        if (example == null)
        {
            if (user == null) return "";
            return user.Render(e => ValueFor(e.Key, e.Value), newline);
        }

        var parts = new List<string>();
        foreach (var line in example.Lines)
        {
            if (line is EnvEntry e)
            {
                // Schreibweise (export, Anführungszeichen, Inline-Kommentar) von dort, wo der Wert herkommt
                var style = user != null && user.Entries.TryGetValue(e.Key, out var ue) ? ue : e;
                parts.Add(style.Render(ValueFor(e.Key, e.Value)));
            }
            else
            {
                parts.Add((string)line);
            }
        }

        if (user != null)
        {
            var extra = user.Order.Where(k => !example.Entries.ContainsKey(k)).ToList();
            if (extra.Count > 0)
            {
                if (parts.Count > 0 && parts[^1].Length > 0) parts.Add("");
                // Beschreibung-Kommentare der eigenen Keys mitnehmen
                var wanted = new HashSet<string>(extra, StringComparer.OrdinalIgnoreCase);
                var pendingComments = new List<string>();
                foreach (var line in user.Lines)
                {
                    if (line is string s)
                    {
                        if (s.TrimStart().StartsWith('#') && !SectionMarker().IsMatch(s.Trim()))
                            pendingComments.Add(s);
                        else
                            pendingComments.Clear();
                    }
                    else if (line is EnvEntry ue)
                    {
                        if (wanted.Contains(ue.Key))
                        {
                            parts.AddRange(pendingComments);
                            parts.Add(ue.Render(ValueFor(ue.Key, ue.Value)));
                        }
                        pendingComments.Clear();
                    }
                }
            }
        }
        while (parts.Count > 0 && parts[^1].Length == 0) parts.RemoveAt(parts.Count - 1);
        return string.Join(newline, parts) + newline;
    }

    /// <summary>Zeilenende der vorhandenen Datei, sonst CRLF (Windows-Skripte).</summary>
    internal static string NewlineOf(string? text) =>
        text != null && text.Contains('\n') && !text.Contains("\r\n") ? "\n" : "\r\n";

    [GeneratedRegex(@"^(export\s+)?([A-Za-z_][A-Za-z0-9_.-]*)\s*=\s*(.*)$")]
    private static partial Regex EntryLine();

    [GeneratedRegex(@"^(?:##\s*(.+)|#\s*section:\s*(.+))$", RegexOptions.IgnoreCase)]
    private static partial Regex SectionMarker();

    [GeneratedRegex(@"^-?\d+$")]
    private static partial Regex IntValue();

    [GeneratedRegex(@"^-?(\d+\.\d+|\d+(\.\d+)?[eE][+-]?\d+)$")]
    private static partial Regex NumberValue();
}
