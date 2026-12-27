using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Was eine Karte vom Editor braucht, mehr nicht. Im Test reicht dafür ein kleiner Ersatz.</summary>
internal interface IFieldHost
{
    ConfigDocument Document { get; }
    bool IsReadOnly { get; }
    string SectionLabel(string name);
    void ToggleFavorite(FieldViewModel field);
    void OpenUserFile();
    void OnFieldSaved(FieldViewModel field);
    /// <summary>Sofort neu laden, z. B. wenn eine Liste beim Verschieben schon anders in der Datei stand.</summary>
    void ReloadNow();
    /// <summary>Kurze Meldung unten im Fenster.</summary>
    void Info(string message);
}
