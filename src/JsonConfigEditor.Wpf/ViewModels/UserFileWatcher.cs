using System.Windows.Threading;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>
/// Meldet Änderungen an der User-Datei, entprellt und auf dem UI-Thread. Ob es das eigene Schreiben war,
/// entscheidet <see cref="Core.UserFileSync"/>.
/// </summary>
internal sealed class UserFileWatcher : IDisposable
{
    private readonly DispatcherTimer _debounce;
    private FileSystemWatcher? _watcher;
    private Dispatcher? _uiDispatcher = Dispatcher.CurrentDispatcher;

    public UserFileWatcher(string userFile, Action changed)
    {
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); changed(); };

        var dir = Path.GetDirectoryName(userFile)!;
        try
        {
            Directory.CreateDirectory(dir);
            _watcher = new FileSystemWatcher(dir, Path.GetFileName(userFile))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            // Events kommen auf einem Threadpool-Thread
            FileSystemEventHandler kick = (_, _) => KickFromAnyThread();
            _watcher.Changed += kick;
            _watcher.Created += kick;
            _watcher.Deleted += kick;
            _watcher.Renamed += (_, _) => KickFromAnyThread();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // ohne Überwachung geht's auch, dann eben kein Auto-Reload
        }
    }

    /// <summary>Wartende Meldung verwerfen, weil gerade ohnehin neu geladen wird.</summary>
    public void CancelPending() => _debounce.Stop();

    private void KickFromAnyThread() => _uiDispatcher?.BeginInvoke(() =>
    {
        if (_uiDispatcher == null) return; // inzwischen geschlossen
        _debounce.Stop();
        _debounce.Start();
    });

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
        _debounce.Stop();
        _uiDispatcher = null;
    }
}
