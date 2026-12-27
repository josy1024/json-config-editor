namespace JsonConfigEditor.Wpf.ViewModels;

public sealed class SavedEventArgs(IReadOnlyList<string> changedKeys, bool restartRequired) : EventArgs
{
    /// <summary>Alle seit dem Öffnen gespeicherten Keys.</summary>
    public IReadOnlyList<string> ChangedKeys { get; } = changedKeys;
    /// <summary>Mindestens ein gespeicherter Key gilt erst nach Neustart der App.</summary>
    public bool RestartRequired { get; } = restartRequired;
    /// <summary>Der Key, der gerade gespeichert wurde.</summary>
    public string? LastKey { get; init; }
}
