using System.Diagnostics;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Was der Anwender mit der User-Datei als Ganzes tun kann: öffnen, sichern, wiederherstellen.</summary>
/// <param name="document">Null, solange nichts geladen ist (Ladefehler).</param>
/// <param name="info">Kurze Meldung unten im Fenster.</param>
/// <param name="replaced">Die Datei wurde ersetzt, die Anzeige muss alle Werte neu holen.</param>
internal sealed class UserFileCommands(Func<ConfigDocument?> document, Action<string> info, Action replaced)
{
    private ConfigDocument? Document => document();

    public void OpenFile()
    {
        if (Document == null) return;
        var path = Document.Paths.UserFile;
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                AtomicFile.WriteAllText(path, "{\n}\n");
            }
            TextFileOpener.Open(path);
        }
        catch (Exception ex) { info("Konnte die Datei nicht öffnen: " + ex.Message); }
    }

    public void OpenFolder()
    {
        if (Document == null) return;
        var dir = Path.GetDirectoryName(Document.Paths.UserFile)!;
        try
        {
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { info("Konnte den Ordner nicht öffnen: " + ex.Message); }
    }

    public void BackupBroken()
    {
        if (Document == null) return;
        try
        {
            var backup = ConfigWriter.BackupBrokenUserFile(Document);
            replaced();
            info($"Sicherung angelegt: {Path.GetFileName(backup)}. Du startest mit den Standardwerten.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ConfigEditorException)
        {
            info("Sicherung fehlgeschlagen: " + ex.Message);
        }
    }

    public void RestoreLastGood()
    {
        if (Document == null) return;
        try
        {
            var broken = ConfigWriter.RestoreLastGood(Document);
            replaced();
            info("Letzter guter Stand ist zurück" + (broken != null ? $", die kaputte Fassung liegt als {Path.GetFileName(broken)} daneben." : "."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ConfigEditorException or InvalidOperationException)
        {
            info("Wiederherstellen fehlgeschlagen: " + ex.Message);
        }
    }
}
