namespace JsonConfigEditor.Core;

public enum ReloadOutcome
{
    /// <summary>Nur das eigene Schreiben, nichts neu geladen.</summary>
    Unchanged,
    /// <summary>Datei nicht lesbar, siehe <see cref="ReloadResult.Error"/>. Die Felder bleiben, wie sie sind.</summary>
    Failed,
    /// <summary>Neu geladen, die User-Datei ist kaputt (<see cref="ConfigDocument.UserFileError"/>).</summary>
    Broken,
    /// <summary>Neu geladen, die User-Datei war kaputt und ist wieder in Ordnung.</summary>
    Repaired,
    /// <summary>Neu geladen, es gibt Keys, die erst nach neuem Öffnen erscheinen.</summary>
    ReloadedWithNewKeys,
    Reloaded,
}

public sealed record ReloadResult(ReloadOutcome Outcome, string? Error = null)
{
    /// <summary>Das Dokument wurde neu gelesen, die Anzeige muss nachziehen.</summary>
    public bool DocumentChanged => Outcome is not (ReloadOutcome.Unchanged or ReloadOutcome.Failed);
}

/// <summary>
/// Entscheidet nach einer Meldung der Dateiüberwachung, ob neu geladen wird: eigenes Schreiben nicht, fremdes schon.
/// Ohne Watcher und Timer, die liefert der Aufrufer.
/// </summary>
public sealed class UserFileSync : IDisposable
{
    private readonly ConfigDocument _document;
    private string? _lastWritten;

    public UserFileSync(ConfigDocument document)
    {
        _document = document;
        ConfigWriter.Written += OnWritten;
    }

    public ReloadResult Reload() => Reload(wait: true);

    /// <param name="wait">false = nicht warten. Ist eine Datei gerade gesperrt, kommt <see cref="FileBusyException"/> und nichts hat sich geändert.</param>
    internal ReloadResult Reload(bool wait)
    {
        var path = _document.Paths.UserFile;
        try
        {
            var text = File.Exists(path) ? SafeFile.ReadText(path, "User-Datei", out _, ExitCodes.BrokenFile, wait ? 4 : 1) : null;
            // eigenes Schreiben: nichts zu tun, außer die App hatte kurz davor auch geschrieben (steht dann schon mit drin)
            if (text != null && text == _lastWritten && !_document.HasUnseenChanges) return new(ReloadOutcome.Unchanged);

            var hadError = _document.UserFileError != null;
            var newKeys = _document.Reload(wait);
            _lastWritten = text;
            return new(_document.UserFileError != null ? ReloadOutcome.Broken
                : hadError ? ReloadOutcome.Repaired
                : newKeys ? ReloadOutcome.ReloadedWithNewKeys
                : ReloadOutcome.Reloaded);
        }
        catch (ConfigEditorException ex) when (wait || ex is not FileBusyException)
        {
            // gesperrt/kein Zugriff: SafeFile hat schon ein paar Mal probiert, nicht endlos weiter
            return new(ReloadOutcome.Failed, ex.Message);
        }
    }

    private void OnWritten(string path, string text)
    {
        if (string.Equals(path, _document.Paths.UserFile, StringComparison.OrdinalIgnoreCase)) _lastWritten = text;
    }

    public void Dispose() => ConfigWriter.Written -= OnWritten;
}
