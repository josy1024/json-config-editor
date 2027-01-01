namespace JsonConfigEditor.Core;

/// <summary>Welches Dateiformat der Editor bearbeitet. Env = .env mit .example.env/.env.example als Defaults, ganz ohne JSON.</summary>
public enum ConfigFormat { Json, Env }

/// <summary>Aufgelöste Dateipfade (Umgebungsvariablen expandiert, absolut).</summary>
public sealed record ConfigPaths(string BaseFile, string UserFile, string? MachineFile, string? DescriptorFile, string? AppName,
    ConfigFormat Format = ConfigFormat.Json)
{
    public bool IsEnv => Format == ConfigFormat.Env;

    public const string DefaultUserFileName = "appsettings.local.json";
    public const string DefaultMachineFileName = "appsettings.json";

    /// <summary>Descriptor lesen (falls angegeben oder neben der Basisdatei gefunden) und Pfade auflösen.</summary>
    public static (ConfigPaths Paths, EditorDescriptor? Descriptor) Resolve(ConfigEditorOptions o)
    {
        string? descriptorPath = SafeFile.FullPath(o.DescriptorPath, what: "Descriptor-Pfad");
        var explicitBase = SafeFile.FullPath(o.BasePath, what: "Basisdatei");
        var explicitUser = SafeFile.FullPath(o.UserPath, what: "User-Datei");
        if (EnvFile.IsEnvFileName(explicitBase) || EnvFile.IsEnvFileName(explicitUser))
            return (ResolveEnv(o, descriptorPath, explicitBase, explicitUser), null);
        if (descriptorPath == null && explicitBase != null)
        {
            // appsettings.json → appsettings.editor.json daneben
            var sibling = Path.Combine(Path.GetDirectoryName(explicitBase)!, Path.GetFileNameWithoutExtension(explicitBase) + ".editor.json");
            if (File.Exists(sibling)) descriptorPath = sibling;
        }
        if (o.DescriptorPath != null)
        {
            if (Directory.Exists(descriptorPath))
                throw new ConfigEditorException($"Descriptor-Pfad ist ein Ordner: {descriptorPath}", ExitCodes.BadArguments);
            if (!File.Exists(descriptorPath))
                throw new ConfigEditorException($"Descriptor nicht gefunden: {descriptorPath}", ExitCodes.BadArguments);
        }

        var descriptor = descriptorPath != null ? EditorDescriptor.Load(descriptorPath) : null;
        var app = descriptor?.App;
        var appName = Clean(o.AppName) ?? Clean(app?.Name);
        if (appName != null && appName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ConfigEditorException($"App-Name \"{appName}\" taugt nicht als Ordnername.", ExitCodes.BadArguments);

        string? basePath = explicitBase;
        if (basePath == null)
        {
            if (descriptorPath == null)
                throw new ConfigEditorException("Keine Basisdatei: Descriptor-Pfad oder --base angeben.", ExitCodes.BadArguments);
            basePath = SafeFile.FullPath(app?.Base ?? "appsettings.json", Path.GetDirectoryName(descriptorPath), "app.base im Descriptor")!;
        }

        var userPath = SafeFile.FullPath(o.UserPath, what: "User-Datei") ?? SafeFile.FullPath(app?.UserFile, what: "app.userFile im Descriptor")
            ?? (appName != null
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), appName, DefaultUserFileName)
                : null)
            ?? throw new ConfigEditorException("User-Datei unbekannt: --user oder --app angeben (oder app.userFile im Descriptor).", ExitCodes.BadArguments);

        var machinePath = SafeFile.FullPath(o.MachinePath, what: "Machine-Datei") ?? SafeFile.FullPath(app?.MachineFile, what: "app.machineFile im Descriptor")
            ?? (appName != null
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), appName, DefaultMachineFileName)
                : null);

        if (Same(userPath, basePath))
            throw new ConfigEditorException("User-Datei und Basisdatei sind dieselbe Datei, die Basis wird nie geschrieben.", ExitCodes.BadArguments);
        if (Same(userPath, machinePath))
            throw new ConfigEditorException("User-Datei und Machine-Datei sind dieselbe Datei.", ExitCodes.BadArguments);
        if (Same(userPath, descriptorPath))
            throw new ConfigEditorException("User-Datei und Descriptor sind dieselbe Datei.", ExitCodes.BadArguments);
        if (Same(basePath, descriptorPath))
            throw new ConfigEditorException("Basisdatei und Descriptor sind dieselbe Datei. Im Descriptor zeigt app.base auf die appsettings.json.", ExitCodes.BadArguments);

        return (new ConfigPaths(basePath, userPath, machinePath, descriptorPath, appName), descriptor);
    }

    /// <summary>
    /// .env-Modus: Basis = .example.env/.env.example (Defaults, nie geschrieben), User = .env.
    /// Beide dürfen in verschiedenen Ordnern liegen (Beispiel im Repo, .env in der Config).
    /// Fehlt die Beispiel-Datei, öffnet die .env allein; fehlt die .env, entsteht sie beim ersten Speichern.
    /// </summary>
    private static ConfigPaths ResolveEnv(ConfigEditorOptions o, string? descriptorPath, string? explicitBase, string? explicitUser)
    {
        if (descriptorPath != null)
            throw new ConfigEditorException("Descriptor und .env gehen nicht zusammen: im .env-Modus gibt es keinen Descriptor.", ExitCodes.BadArguments);
        if (!string.IsNullOrWhiteSpace(o.MachinePath))
            throw new ConfigEditorException("--machine gibt es im .env-Modus nicht (keine IT-Ebene).", ExitCodes.BadArguments);

        string basePath, userPath;
        if (explicitBase != null && EnvFile.IsExampleFileName(explicitBase))
        {
            basePath = explicitBase;
            userPath = explicitUser ?? Path.Combine(Path.GetDirectoryName(basePath)!, EnvFile.UserFileName);
        }
        else if (explicitUser != null)
        {
            userPath = explicitUser;
            basePath = explicitBase ?? EnvFile.ExampleBeside(userPath);
        }
        else if (explicitBase != null)
        {
            // --base zeigt auf die .env selbst: sie ist das Schreibziel, Defaults daneben suchen
            userPath = explicitBase;
            basePath = EnvFile.ExampleBeside(userPath);
        }
        else
        {
            throw new ConfigEditorException("Keine .env-Datei angegeben.", ExitCodes.BadArguments);
        }

        if (!EnvFile.IsExampleFileName(basePath))
            throw new ConfigEditorException($"Basisdatei im .env-Modus muss {EnvFile.ExampleFileName} oder {EnvFile.ExampleFileNameAlt} heißen: {basePath}", ExitCodes.BadArguments);
        if (Same(userPath, basePath))
            throw new ConfigEditorException("User-Datei und Beispiel-Datei sind dieselbe Datei, die Beispiel-Datei wird nie geschrieben.", ExitCodes.BadArguments);
        if (!File.Exists(basePath) && !File.Exists(userPath))
            throw new ConfigEditorException(
                $"Weder {Path.GetFileName(basePath)} noch {Path.GetFileName(userPath)} gefunden: {Path.GetDirectoryName(userPath)}",
                ExitCodes.BrokenFile);

        var appName = Clean(o.AppName) ?? OpenTarget.AppNameFromFolder(userPath);
        return new ConfigPaths(basePath, userPath, null, null, appName, ConfigFormat.Env);
    }

    private static bool Same(string? a, string? b) => a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
