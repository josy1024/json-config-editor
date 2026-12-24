# Editor in eine eigene App einbinden

Kurzanleitung für andere Projekte: Editor starten, zu einem Feld springen, Version prüfen, Download absichern. Alle Regeln im Detail: [SPEC](SPEC.md).

## Was die App mitbringt

1. `appsettings.json` mit den Standardwerten. Der Editor schreibt sie nie.
2. `appsettings.editor.json` daneben: Pfade, Labels, Abschnitte ([Beispiel](../samples/testapp/TestApp.editor.json), [Attribute](../README.md)).
3. Den Editor als EXE, am besten auf eine Version festgelegt. Er braucht die .NET 10 Desktop Runtime.

Der Editor schreibt nur die User-Datei. Die App lädt sie neu (`reloadOnChange: true`), eine weitere Schnittstelle gibt es nicht.

## Starten

| Ziel | Aufruf |
|---|---|
| alles zeigen | `JsonConfigEditor.exe "<descriptor>" --owner-pid <pid>` |
| zu einem Abschnitt | `… --section Audio` |
| zu einem Feld (ab 0.5.0) | `… --section Audio --search "Latency"` |

* `--owner-pid`: Der Editor schließt sich, wenn die App endet.
* Ist er für diese User-Datei schon offen, kommt das Fenster nach vorne und springt dort hin. Die App muss sich nichts merken.

```csharp
using System.Diagnostics;

public static class SettingsEditor
{
    private static readonly Version SearchSince = new(0, 5, 0);

    /// <param name="section">Name oder Label des Abschnitts.</param>
    /// <param name="field">Label des Felds aus dem Descriptor (oder der Key, z. B. "Audio:LatencyMs").</param>
    public static void Open(string editorExe, string descriptor, string? section = null, string? field = null)
    {
        var start = new ProcessStartInfo(editorExe) { UseShellExecute = false };
        start.ArgumentList.Add(descriptor);
        start.ArgumentList.Add("--owner-pid");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        if (section != null)
        {
            start.ArgumentList.Add("--section");
            start.ArgumentList.Add(section);
        }
        if (field != null && SupportsSearch(editorExe))
            start.ArgumentList.Add("--search=" + field);
        Process.Start(start)?.Dispose();
    }

    // Bis 0.4.6 bricht der Editor bei --search mit "Unbekannte Option" ab
    private static bool SupportsSearch(string exe)
    {
        var v = FileVersionInfo.GetVersionInfo(exe);
        return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart) >= SearchSince;
    }
}
```

`ArgumentList` setzt die Anführungszeichen selbst, Leerzeichen in Pfad oder Feldname sind kein Problem.

## Zu einem Feld springen

* **Das Label aus dem Descriptor übergeben, nicht das getippte Wort.** Der Editor sucht in Label, Beschreibung, Key, Abschnitt und Auswahl. Synonyme oder Übersetzungen kennt er nicht, die löst die App vorher auf.
* **Immer `--section` mitgeben.** Heißen Felder in mehreren Abschnitten gleich, entscheidet der Abschnitt. Und ein älterer Editor springt dann wenigstens dorthin.
* Das gemeinte Feld bekommt ein paar Sekunden einen Rahmen, geändert wird nichts. Esc löscht die Suche.
* Erweiterte Felder blendet der Editor dafür ein, Filter setzt er auf "Alle" zurück.
* Feld ohne `label` im Descriptor: den Key nehmen (`Audio:LatencyMs`).
* Ohne Treffer zeigt der Editor "0 Treffer". Ein Test in der App lohnt sich: Jedes Sprungziel steht als Label oder Key im Descriptor.

## Version festlegen und laden

Von den [Releases](https://github.com/josy1024/json-config-editor/releases) die Version **und** den SHA256 der Zip aus `SHA256SUMS.txt` in die App eintragen:

```
https://github.com/josy1024/json-config-editor/releases/download/v<version>/JsonConfigEditor-<version>-win-x64.zip
```

Nach dem Download den Hash prüfen, bei Abweichung verwerfen. Erst dann entpacken und starten. Bei jedem Versionswechsel beide Werte zusammen ändern.

## Prüfen

```powershell
JsonConfigEditor.exe "appsettings.editor.json" --validate
```

Exit-Code `0` heißt in Ordnung, `3` falscher Parameter, `4` Problem im Descriptor oder in den Werten. Passt gut in den Build der App.

## Als DLL (nur WPF)

```csharp
ConfigEditorWindow.Show(new ConfigEditorOptions
{
    DescriptorPath = "appsettings.editor.json",
    InitialSection = "Audio",
    InitialSearch = "Latency",
}, owner);
```

Fenster schon offen: `window.Activate("Audio", "Latency")`. Die DLL einzubetten macht die App zum abgeleiteten Werk (AGPL), der Start als EXE nicht.
