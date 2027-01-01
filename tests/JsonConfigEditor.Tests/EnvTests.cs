using System.Text.Json.Nodes;
using JsonConfigEditor.App;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Tests;

/// <summary>.env-Modus: Defaults aus .example.env/.env.example, geschrieben wird die vollständige .env, kein JSON.</summary>
public class EnvTests
{
    // Bereinigt nach dem echten Beispiel aus prusaslicer-lua (tools/.env.example):
    // Kopfblock mit Kopier-Anleitung, Leerzeile, dann der Key.
    private const string PrusaExample =
        "# save_3mf config -- template, no personal values in the repo.\r\n" +
        "#\r\n" +
        "# Copy this file to:\r\n" +
        "#   $env:APPDATA\\prusaslicer-lua\\.env\r\n" +
        "# and edit it there. Config never goes into the program/repo folder.\r\n" +
        "\r\n" +
        "SAVE_3MF_FOLDER=$env:OneDrive\\3dp\r\n";

    private sealed class EnvDir : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "jce-env-tests", Guid.NewGuid().ToString("N"));
        public string ExampleDir => Path.Combine(Root, "repo", "tools");
        public string UserDir => Path.Combine(Root, "config", "prusaslicer-lua");
        public string Example => Path.Combine(ExampleDir, ".env.example");
        public string ExampleEnv => Path.Combine(ExampleDir, ".example.env");
        public string User => Path.Combine(UserDir, ".env");

        public EnvDir()
        {
            Directory.CreateDirectory(ExampleDir);
            Directory.CreateDirectory(UserDir);
        }

        public EnvDir WithExample(string text, string? path = null)
        {
            File.WriteAllText(path ?? Example, text);
            return this;
        }

        public EnvDir WithUser(string text)
        {
            File.WriteAllText(User, text);
            return this;
        }

        public ConfigDocument Load() => ConfigDocument.Load(new ConfigEditorOptions { BasePath = Example, UserPath = User });

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); } catch (Exception) { /* egal */ }
        }
    }

    [Fact]
    public void Kopfblock_ist_keine_Beschreibung_und_Pfad_mit_env_Variable()
    {
        using var t = new EnvDir().WithExample(PrusaExample);
        var doc = t.Load();

        Assert.True(doc.IsEnv);
        var f = doc.Find("SAVE_3MF_FOLDER")!;
        Assert.Null(f.Description); // Kopfblock durch Leerzeile getrennt
        Assert.Equal(FieldKind.Path, f.Kind);
        Assert.Equal("$env:OneDrive\\3dp", f.StringValue);
        Assert.Equal(ValueOrigin.Default, f.Origin);
        Assert.False(f.IsChanged);
    }

    [Fact]
    public void Kommentar_direkt_ueber_Key_ist_Beschreibung_Abschnitte_aus_Markern()
    {
        using var t = new EnvDir().WithExample(
            "## Ausgabe\n# Zielordner für Exporte\n# zweite Zeile\nOUT_DIR=C:\\export\n\n# section: Netz\n# Port des Servers\nPORT=8080\nDEBUG=true\nFAKTOR=1.5\nNAME=Hallo Welt\n");
        var doc = t.Load();

        Assert.Equal("Zielordner für Exporte" + Environment.NewLine + "zweite Zeile", doc.Find("OUT_DIR")!.Description);
        Assert.Equal("Ausgabe", doc.Find("OUT_DIR")!.Section);
        Assert.Equal("Netz", doc.Find("PORT")!.Section);
        Assert.Equal(FieldKind.Int, doc.Find("PORT")!.Kind);
        Assert.Equal(FieldKind.Bool, doc.Find("DEBUG")!.Kind);
        Assert.Equal(FieldKind.Number, doc.Find("FAKTOR")!.Kind);
        Assert.Equal(FieldKind.String, doc.Find("NAME")!.Kind);
        Assert.Equal("Netz", doc.Find("DEBUG")!.Section); // Abschnitt gilt bis zum naechsten Marker
    }

    [Fact]
    public void Getrennte_Ordner_Speichern_schreibt_vollstaendige_env_nur_ins_Ziel()
    {
        using var t = new EnvDir().WithExample(PrusaExample + "DEBUG=false\r\n");
        var doc = t.Load();

        ConfigWriter.Set(doc, "SAVE_3MF_FOLDER", JsonValue.Create(@"D:\Meine 3D-Drucke"));

        var text = File.ReadAllText(t.User);
        Assert.Contains("SAVE_3MF_FOLDER=\"D:\\Meine 3D-Drucke\"", text); // Leerzeichen -> Anführungszeichen
        Assert.Contains("DEBUG=false", text); // vollständig, nicht sparse
        Assert.Contains("# Copy this file to:", text); // Kopfblock bleibt
        Assert.Contains("\r\n", text);
        Assert.Equal(PrusaExample + "DEBUG=false\r\n", File.ReadAllText(t.Example)); // Beispiel nie angefasst
        Assert.True(doc.Find("SAVE_3MF_FOLDER")!.IsChanged);
        Assert.Equal(ValueOrigin.User, doc.Find("SAVE_3MF_FOLDER")!.Origin);
    }

    [Fact]
    public void Rohe_env_Form_bleibt_beim_Speichern_eines_anderen_Keys()
    {
        using var t = new EnvDir().WithExample(PrusaExample + "DEBUG=false\n")
            .WithUser("SAVE_3MF_FOLDER=$env:OneDrive\\3dp\nDEBUG=false\n");
        var doc = t.Load();

        ConfigWriter.Set(doc, "DEBUG", JsonValue.Create(true));

        var text = File.ReadAllText(t.User);
        Assert.Contains("SAVE_3MF_FOLDER=$env:OneDrive\\3dp", text); // nicht absolut expandiert
        Assert.Contains("DEBUG=true", text);
    }

    [Fact]
    public void Neue_Beispiel_Keys_kommen_dazu_eigene_Keys_bleiben_am_Ende()
    {
        using var t = new EnvDir().WithExample("A=1\nNEU=standard\n")
            .WithUser("A=2\n# mein eigener Key\nMEIN=wert\n");
        var doc = t.Load();

        Assert.Equal(ConfigSection.OtherName, doc.Find("MEIN")!.Section);
        ConfigWriter.Set(doc, "A", JsonValue.Create(3));

        var text = File.ReadAllText(t.User);
        Assert.Contains("A=3", text);
        Assert.Contains("NEU=standard", text); // neuer Key aus dem Beispiel ergänzt
        Assert.Contains("# mein eigener Key", text);
        Assert.True(text.IndexOf("MEIN=wert", StringComparison.Ordinal) > text.IndexOf("NEU=standard", StringComparison.Ordinal));
    }

    [Fact]
    public void Zuruecksetzen_schreibt_Default_zurueck_Key_bleibt()
    {
        using var t = new EnvDir().WithExample(PrusaExample)
            .WithUser("SAVE_3MF_FOLDER=D:\\anders\n");
        var doc = t.Load();
        Assert.True(doc.Find("SAVE_3MF_FOLDER")!.IsChanged);

        ConfigWriter.Reset(doc, "SAVE_3MF_FOLDER");

        Assert.Contains("SAVE_3MF_FOLDER=$env:OneDrive\\3dp", File.ReadAllText(t.User));
        Assert.False(doc.Find("SAVE_3MF_FOLDER")!.IsChanged);
        Assert.True(doc.Find("SAVE_3MF_FOLDER")!.HasUser); // Key steht weiter in der .env
    }

    [Fact]
    public void Doppelte_Keys_sind_Fehler_nichts_wird_ueberschrieben()
    {
        using var t = new EnvDir().WithExample("A=1\n").WithUser("A=2\nA=3\n");
        var doc = t.Load();
        Assert.NotNull(doc.UserFileError);
        Assert.Contains("doppelt", doc.UserFileError);

        var r = ConfigValidation.Run(new ConfigEditorOptions { BasePath = t.Example, UserPath = t.User });
        Assert.Equal(ExitCodes.BrokenFile, r.ExitCode);

        Assert.Throws<ConfigEditorException>(() => ConfigWriter.Set(doc, "A", JsonValue.Create(9)));
        Assert.Equal("A=2\nA=3\n", File.ReadAllText(t.User));
    }

    [Fact]
    public void Doppelte_Keys_im_Beispiel_sind_Fehler()
    {
        using var t = new EnvDir().WithExample("A=1\nA=2\n");
        var ex = Assert.Throws<ConfigEditorException>(() => t.Load());
        Assert.Equal(ExitCodes.BrokenFile, ex.ExitCode);
    }

    [Fact]
    public void EnvExample_und_ExampleEnv_gleichwertig_ExampleEnv_gewinnt()
    {
        using var t = new EnvDir().WithExample("A=aus-env-example\n");
        t.WithExample("A=aus-example-env\n", t.ExampleEnv);
        // Positionsparameter .env: Beispiel daneben suchen, .example.env gewinnt
        var userBeside = Path.Combine(t.ExampleDir, ".env");
        var o = new ConfigEditorOptions();
        OpenTarget.Apply(o, userBeside);
        Assert.Equal(t.ExampleEnv, o.BasePath);
        Assert.Equal(userBeside, o.UserPath);

        // nur .env.example da: die wird genommen
        File.Delete(t.ExampleEnv);
        var o2 = new ConfigEditorOptions();
        OpenTarget.Apply(o2, userBeside);
        Assert.Equal(t.Example, o2.BasePath);
    }

    [Fact]
    public void Positionsparameter_Ordner_und_BeispielDatei()
    {
        using var t = new EnvDir().WithExample(PrusaExample);

        var o = new ConfigEditorOptions();
        OpenTarget.Apply(o, t.ExampleDir); // Ordner nur mit .env.example
        Assert.Equal(t.Example, o.BasePath);
        Assert.Equal(Path.Combine(t.ExampleDir, ".env"), o.UserPath);

        var o2 = new ConfigEditorOptions();
        OpenTarget.Apply(o2, t.Example);
        Assert.Equal(t.Example, o2.BasePath);
        Assert.Equal(Path.Combine(t.ExampleDir, ".env"), o2.UserPath);

        var cmd = CommandLine.Parse([t.ExampleDir]);
        Assert.True(cmd.HasTarget);
        Assert.Contains(".env", CommandLine.Usage);
    }

    [Fact]
    public void Ohne_Beispiel_oeffnet_env_allein_kein_Zuruecksetzen()
    {
        using var t = new EnvDir().WithUser("TOKEN=abc\nPORT=1234\n");
        var doc = ConfigDocument.Load(new ConfigEditorOptions { UserPath = t.User });

        Assert.True(doc.IsEnv);
        Assert.Equal("abc", doc.Find("TOKEN")!.StringValue);
        Assert.Throws<InvalidOperationException>(() => ConfigWriter.Reset(doc, "TOKEN"));

        ConfigWriter.Set(doc, "PORT", JsonValue.Create(9999));
        var text = File.ReadAllText(t.User);
        Assert.Contains("TOKEN=abc", text);
        Assert.Contains("PORT=9999", text);
    }

    [Fact]
    public void Export_Quotes_InlineKommentar_bleiben()
    {
        using var t = new EnvDir().WithExample("export NAME = \"Hallo Welt\" # Anzeigename\nEINFACH='a b'\nZAHL=5 # Anzahl\n");
        var doc = t.Load();
        Assert.Equal("Hallo Welt", doc.Find("NAME")!.StringValue);
        Assert.Equal("a b", doc.Find("EINFACH")!.StringValue);

        ConfigWriter.Set(doc, "ZAHL", JsonValue.Create(6));
        var text = File.ReadAllText(t.User);
        Assert.Contains("export NAME=\"Hallo Welt\" # Anzeigename", text);
        Assert.Contains("EINFACH='a b'", text);
        Assert.Contains("ZAHL=6 # Anzahl", text);
    }

    [Fact]
    public void Favoriten_gibt_es_im_env_Modus_nicht()
    {
        using var t = new EnvDir().WithExample("A=1\n");
        var doc = t.Load();
        Assert.Empty(doc.Favorites);
        Assert.Throws<InvalidOperationException>(() => ConfigWriter.SetFavorites(doc, ["A"]));
        Assert.False(File.Exists(t.User)); // nichts geschrieben, kein _jsonConfigEditor
    }

    [Fact]
    public void Validate_env_ok_und_falscher_Typ()
    {
        using var t = new EnvDir().WithExample("PORT=8080\n").WithUser("PORT=keine-zahl\n");
        var r = ConfigValidation.Run(new ConfigEditorOptions { BasePath = t.Example, UserPath = t.User });
        Assert.Equal(ExitCodes.ValidationFailed, r.ExitCode);
        Assert.Contains(r.Problems, p => p.Contains("PORT"));

        t.WithUser("PORT=9090\n");
        var ok = ConfigValidation.Run(new ConfigEditorOptions { BasePath = t.Example, UserPath = t.User });
        Assert.Equal(ExitCodes.Ok, ok.ExitCode);
    }

    [Fact]
    public void Sample_env_ist_gueltig_und_Kopf_keine_Beschreibung()
    {
        var dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "samples", "env"));
        var example = Path.Combine(dir, ".env.example");
        Assert.True(File.Exists(example), example);
        var doc = ConfigDocument.Load(new ConfigEditorOptions
        {
            BasePath = example,
            UserPath = Path.Combine(Path.GetTempPath(), "jce-env-sample-" + Guid.NewGuid().ToString("N"), ".env"),
        });
        Assert.True(doc.IsEnv);
        Assert.Null(doc.Find("SAVE_3MF_FOLDER")!.Description);
    }
}
