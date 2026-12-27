using System.Diagnostics;

namespace JsonConfigEditor.Core;

/// <summary>
/// Textdatei zum Bearbeiten öffnen. Den Pfad der User-Datei bestimmt der Descriptor, er kann also auch auf ein
/// Skript zeigen (.cmd, .js …). Windows würde das ausführen statt anzeigen. Darum bekommt nur eine Endung,
/// die sicher Text ist, das Standardprogramm, alles andere geht in den Windows-Editor.
/// </summary>
public static class TextFileOpener
{
    private static readonly string[] TextExtensions = [".json", ".log"];

    /// <summary>Darf Windows das Programm wählen?</summary>
    public static bool UsesDefaultProgram(string path) =>
        TextExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Womit <paramref name="path"/> geöffnet wird.</summary>
    public static ProcessStartInfo StartInfo(string path) =>
        UsesDefaultProgram(path) ? new ProcessStartInfo(path) { UseShellExecute = true } : Notepad(path);

    /// <summary>Öffnen. Gibt es kein Standardprogramm, übernimmt der Windows-Editor. Wirft, wenn auch der nicht startet.</summary>
    public static void Open(string path)
    {
        try { Process.Start(StartInfo(path)); }
        catch (Exception ex) when (UsesDefaultProgram(path) && ex is (System.ComponentModel.Win32Exception or InvalidOperationException))
        {
            Process.Start(Notepad(path));
        }
    }

    private static ProcessStartInfo Notepad(string path)
    {
        // voller Pfad: sonst könnte ein "notepad.exe" im aktuellen Ordner gewinnen
        var exe = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        return new(File.Exists(exe) ? exe : "notepad.exe", $"\"{path}\"") { UseShellExecute = true };
    }
}
