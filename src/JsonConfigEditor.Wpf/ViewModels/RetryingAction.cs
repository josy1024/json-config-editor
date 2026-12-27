using System.Windows.Threading;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary><see cref="FileRetry"/> mit Timer: Bei gesperrter Datei bleibt das Fenster bedienbar.</summary>
internal sealed class RetryingAction
{
    private readonly FileRetry _retry = new();
    private readonly DispatcherTimer _timer = new();
    private Action _done = () => { };
    private Action<Exception> _failed = _ => { };

    public RetryingAction() => _timer.Tick += (_, _) => { _timer.Stop(); Attempt(_retry.Retry); };

    public bool IsWaiting => _retry.IsWaiting;

    /// <summary>Sofort versuchen. Eine noch wartende Aktion wird ersetzt. Am Ende läuft genau eines von done und failed.</summary>
    public void Start(Action<bool> action, Action done, Action<Exception> failed)
    {
        _timer.Stop();
        (_done, _failed) = (done, failed);
        Attempt(() => _retry.Start(action));
    }

    /// <summary>Fenster schließt: Wartendes jetzt erledigen, dafür darf es kurz dauern.</summary>
    public void Flush()
    {
        if (!IsWaiting) return;
        _timer.Stop();
        Attempt(_retry.Flush);
    }

    public void Cancel()
    {
        _timer.Stop();
        _retry.Cancel();
    }

    private void Attempt(Func<bool> attempt)
    {
        try
        {
            if (!attempt())
            {
                _timer.Interval = _retry.Delay;
                _timer.Start();
                return;
            }
        }
        catch (Exception ex) when (ex is ConfigEditorException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or KeyNotFoundException)
        {
            _failed(ex);
            return;
        }
        _done();
    }
}
