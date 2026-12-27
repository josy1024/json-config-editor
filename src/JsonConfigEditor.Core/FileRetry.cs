namespace JsonConfigEditor.Core;

/// <summary>Datei gerade von einem anderen Programm gesperrt (Virenscanner, App schreibt). Gleich nochmal versuchen hilft.</summary>
internal sealed class FileBusyException(string message, int exitCode, Exception inner) : ConfigEditorException(message, exitCode, inner)
{
    /// <summary>ERROR_SHARING_VIOLATION oder ERROR_LOCK_VIOLATION.</summary>
    public static bool IsLock(Exception ex) => ex is IOException && (ex.HResult & 0xFFFF) is 32 or 33;
}

/// <summary>
/// Klick, der an die User-Datei muss (zurücksetzen, Liste, Favorit, neu laden): Ist sie gesperrt, wird nicht gewartet,
/// sondern nach <see cref="Delay"/> nochmal versucht. Ohne Timer, den stellt der Aufrufer.
/// Getippte Werte macht <see cref="FieldEdit"/>, die werden viel länger gemerkt.
/// </summary>
internal sealed class FileRetry(int maxRetries = FieldEdit.DefaultQuickRetries)
{
    private Action<bool>? _action;
    private int _retries;

    public bool IsWaiting => _action != null;

    /// <summary>Pause bis zum nächsten Versuch: 100, 200 … 500 ms.</summary>
    public TimeSpan Delay => TimeSpan.FromMilliseconds(100 * Math.Max(1, _retries));

    /// <param name="action">Parameter wait: true = darf kurz warten (nur beim Schließen). Muss sich gefahrlos wiederholen lassen.</param>
    /// <returns>true = erledigt, false = gesperrt, nach <see cref="Delay"/> <see cref="Retry"/>. Alles andere kommt als Exception.</returns>
    public bool Start(Action<bool> action)
    {
        _action = action;
        _retries = 0;
        return Run(wait: false);
    }

    public bool Retry() => Run(wait: false);

    /// <summary>Jetzt oder nie (Fenster schließt): kurz warten. Klappt es nicht, bleibt die Aktion gemerkt.</summary>
    public bool Flush() => Run(wait: true);

    public void Cancel() => _action = null;

    private bool Run(bool wait)
    {
        if (_action == null) return true;
        try
        {
            _action(wait);
            _action = null;
            return true;
        }
        catch (Exception ex) when (IsBusy(ex) && (wait || _retries < maxRetries))
        {
            if (!wait) _retries++;
            return false;
        }
        catch
        {
            _action = null;
            throw;
        }
    }

    // Umbenennen über eine offene Datei meldet Windows als "Zugriff verweigert"
    private static bool IsBusy(Exception ex) => ex is FileBusyException or IOException or UnauthorizedAccessException;
}
