using System.Globalization;
using System.Text.Json.Nodes;

namespace JsonConfigEditor.Core;

/// <summary>Was ein Speicherversuch ergeben hat, und was die Oberfläche danach tun muss.</summary>
public enum SaveOutcome
{
    /// <summary>Es gab nichts zu speichern.</summary>
    Nothing,
    /// <summary>Text passt nicht zum Feld, <see cref="FieldEdit.Error"/> sagt warum.</summary>
    Invalid,
    Saved,
    /// <summary>Datei gerade nicht schreibbar, Wert gemerkt: später <see cref="FieldEdit.Retry"/> aufrufen.</summary>
    RetryLater,
    /// <summary>Zu viele Versuche. Wert bleibt gemerkt, <see cref="FieldEdit.Flush"/> versucht es nochmal.</summary>
    GaveUp,
    /// <summary>Gesperrt oder read-only: ein neuer Versuch ändert nichts, Wert verworfen.</summary>
    Rejected,
}

/// <summary>
/// Eingabe in ein Feld: Text prüfen, speichern, bei gesperrter Datei den Wert merken statt ihn still zu verlieren.
/// Ohne Timer und ohne WPF: Wann gespeichert und neu versucht wird, bestimmt der Aufrufer.
/// </summary>
public sealed class FieldEdit(ConfigDocument document, ConfigField field, int maxRetries = FieldEdit.DefaultMaxRetries)
{
    public const int DefaultMaxRetries = 20;

    private string _text = "";
    private int _retries;

    /// <summary>Gültiger Text eingegeben, aber noch nicht gespeichert (Debounce läuft).</summary>
    public bool IsPending { get; private set; }

    /// <summary>Speichern schlug fehl, der Wert ist gemerkt.</summary>
    public bool HasUnsaved { get; private set; }

    /// <summary>Gemerkter Wert, nur gültig mit <see cref="HasUnsaved"/>.</summary>
    public JsonNode? Unsaved { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Darf ein Neuladen dieses Feld überschreiben? Nein, solange eine Eingabe noch nicht in der Datei ist.</summary>
    public bool CanRefresh => !IsPending && !HasUnsaved;

    /// <summary>Alles verwerfen und beim Stand des Modells beginnen. Gibt den Text dafür zurück.</summary>
    public string Load()
    {
        IsPending = false;
        ClearUnsaved();
        Error = null;
        return _text = FieldValidator.Format(field, CultureInfo.CurrentCulture);
    }

    /// <summary>Getippter Text. true = speicherbar, nach kurzer Pause <see cref="Flush"/> aufrufen.</summary>
    public bool SetText(string text)
    {
        _text = text;
        // Pfade: auch Ungültiges geht erst beim Speichern als Fehler durch, sonst stört die Meldung mitten im Tippen
        IsPending = FieldValidator.TryParse(field, text, CultureInfo.CurrentCulture, out _, out var error)
                    || (field.Kind == FieldKind.Path && !field.HasOptions);
        Error = IsPending ? null : error;
        return IsPending;
    }

    /// <summary>Offene Eingabe sofort speichern (Feld verlassen, Enter, Fenster zu), auch einen gemerkten Wert.</summary>
    public SaveOutcome Flush()
    {
        if (!IsPending) return HasUnsaved ? Save(Unsaved) : SaveOutcome.Nothing;
        IsPending = false;
        if (FieldValidator.TryParse(field, _text, CultureInfo.CurrentCulture, out var value, out var error)) return Save(value);
        Error = error;
        return SaveOutcome.Invalid;
    }

    /// <summary>Gemerkten Wert nochmal versuchen. Tippt der User gerade, hat die neue Eingabe Vorrang.</summary>
    public SaveOutcome Retry() => CanRefresh || IsPending ? SaveOutcome.Nothing : Save(Unsaved);

    public SaveOutcome Save(JsonNode? value)
    {
        try
        {
            ConfigWriter.Set(document, field.Key, value);
            ClearUnsaved();
            Error = null;
            return SaveOutcome.Saved;
        }
        catch (InvalidOperationException ex)
        {
            ClearUnsaved();
            Error = "Nicht gespeichert: " + ex.Message;
            Log.Warn($"{field.Key} nicht gespeichert ({document.Paths.UserFile}): {ex.Message}");
            return SaveOutcome.Rejected;
        }
        catch (Exception ex) when (ex is ConfigEditorException or IOException or UnauthorizedAccessException)
        {
            // Datei gerade gesperrt oder halb geschrieben
            if (!HasUnsaved) Log.Warn($"{field.Key} nicht gespeichert ({document.Paths.UserFile}), versuche es weiter: {ex.Message}");
            HasUnsaved = true;
            Unsaved = value?.DeepClone();
            if (++_retries < maxRetries)
            {
                Error = "Noch nicht gespeichert, neuer Versuch läuft: " + ex.Message;
                return SaveOutcome.RetryLater;
            }
            Error = "Nicht gespeichert: " + ex.Message + " – Feld verlassen oder Enter versucht es nochmal.";
            _retries = 0;
            return SaveOutcome.GaveUp;
        }
    }

    private void ClearUnsaved()
    {
        HasUnsaved = false;
        Unsaved = null;
        _retries = 0;
    }
}
