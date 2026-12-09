using System.Text.Json.Nodes;
using JsonConfigEditor.Core;
using Xunit;

namespace JsonConfigEditor.Tests;

/// <summary>Feste Auswahl als Dropdown (SPEC "Auswahl (options)").</summary>
public class OptionsTests
{
    private const string Base = """{ "Audio": { "Mode": "mic", "Level": 2, "Fast": true } }""";

    private const string Descriptor = """
        { "fields": {
            "Audio:Mode": { "options": [
                { "value": "mic", "label": "Nur Mikrofon" },
                { "value": "global", "label": "Nur Lautsprecher", "description": "z. B. Teams" },
                { "value": "mix", "label": "Mikrofon + Lautsprecher" } ] },
            "Audio:Level": { "type": "int", "options": [0, 1, 2, 3] },
            "Audio:Fast": { "options": [true, false] }
        } }
        """;

    private static TempDir Make(string? user = null)
    {
        var t = new TempDir().WithBase(Base).WithDescriptor(Descriptor);
        return user == null ? t : t.WithUser(user);
    }

    [Fact]
    public void Object_and_short_form_are_read()
    {
        using var t = Make();
        var doc = t.Load();
        var mode = doc.Find("Audio:Mode")!;
        Assert.Equal(["mic", "global", "mix"], mode.Options.Select(o => o.ValueText));
        Assert.Equal("Nur Lautsprecher", mode.Options[1].Label);
        Assert.Equal("z. B. Teams", mode.Options[1].Description);
        Assert.Equal("Nur Mikrofon", mode.SelectedOption!.Label);

        var level = doc.Find("Audio:Level")!;
        Assert.Equal(["0", "1", "2", "3"], level.Options.Select(o => o.Label));
        Assert.Equal("2", level.SelectedOption!.ValueText);
        Assert.True(doc.Find("Audio:Fast")!.SelectedOption!.Value.GetValue<bool>());
        Assert.Empty(doc.Warnings);
    }

    [Fact]
    public void Choosing_writes_the_value_and_default_removes_the_key()
    {
        using var t = Make();
        var doc = t.Load();
        ConfigWriter.Set(doc, "Audio:Mode", JsonValue.Create("mix"));
        Assert.Equal("mix", (string)JsonNode.Parse(t.UserText)!["Audio"]!["Mode"]!);

        ConfigWriter.Set(doc, "Audio:Mode", JsonValue.Create("mic"));
        Assert.False(JsonNode.Parse(t.UserText)!.AsObject().ContainsKey("Audio"));
    }

    [Fact]
    public void Numbers_are_written_as_numbers()
    {
        using var t = Make();
        var doc = t.Load();
        ConfigWriter.Set(doc, "Audio:Level", JsonValue.Create(3.0));
        var written = JsonNode.Parse(t.UserText)!["Audio"]!["Level"]!;
        Assert.Equal(System.Text.Json.JsonValueKind.Number, written.GetValueKind());
        Assert.Equal("3", written.ToJsonString());
    }

    [Fact]
    public void Case_differences_match_and_are_written_in_descriptor_spelling()
    {
        using var t = Make("""{ "Audio": { "Mode": "Global" } }""");
        var doc = t.Load();
        var f = doc.Find("Audio:Mode")!;
        Assert.Equal("global", f.SelectedOption!.ValueText);
        Assert.False(f.HasUnknownValue);

        ConfigWriter.Set(doc, "Audio:Mode", JsonValue.Create("MIX"));
        Assert.Equal("mix", (string)JsonNode.Parse(t.UserText)!["Audio"]!["Mode"]!);
    }

    [Fact]
    public void Unknown_value_is_shown_but_not_changed()
    {
        var user = """{ "Audio": { "Mode": "mixed" } }""";
        using var t = Make(user);
        var doc = t.Load();
        var f = doc.Find("Audio:Mode")!;
        Assert.True(f.HasUnknownValue);
        Assert.Null(f.SelectedOption);
        Assert.Equal(user, t.UserText);
    }

    [Fact]
    public void Value_outside_the_options_is_refused()
    {
        using var t = Make();
        var doc = t.Load();
        Assert.Throws<InvalidOperationException>(() => ConfigWriter.Set(doc, "Audio:Mode", JsonValue.Create("stereo")));
        Assert.False(File.Exists(t.User));
    }

    [Fact]
    public void Bad_entries_are_dropped_with_a_hint()
    {
        using var t = new TempDir()
            .WithBase("""{ "A": "x", "N": 1, "L": ["a"] }""")
            .WithDescriptor("""
                { "fields": {
                    "A": { "options": ["x", "X", 5, { "label": "ohne value" }, "y"] },
                    "N": { "type": "int", "options": ["eins", 1.5, 1] },
                    "L": { "options": ["a"] }
                } }
                """);
        var doc = t.Load();
        Assert.Equal(["x", "y"], doc.Find("A")!.Options.Select(o => o.ValueText));
        Assert.Equal(["1"], doc.Find("N")!.Options.Select(o => o.ValueText));
        Assert.False(doc.Find("L")!.HasOptions);
        Assert.Contains(doc.Warnings, w => w.Contains("A.options[1]") && w.Contains("doppelt"));
        Assert.Contains(doc.Warnings, w => w.Contains("A.options[2]"));
        Assert.Contains(doc.Warnings, w => w.Contains("A.options[3]"));
        Assert.Contains(doc.Warnings, w => w.Contains("L.options"));
    }

    [Fact]
    public void All_entries_invalid_leaves_a_normal_field()
    {
        using var t = new TempDir().WithBase("""{ "A": "x" }""").WithDescriptor("""{ "fields": { "A": { "options": [1, 2] } } }""");
        var doc = t.Load();
        var f = doc.Find("A")!;
        Assert.False(f.HasOptions);
        Assert.Contains(doc.Warnings, w => w.Contains("keinen gültigen Eintrag"));
        ConfigWriter.Set(doc, "A", JsonValue.Create("frei"));
    }

    [Fact]
    public void Options_that_are_not_a_list_cost_only_that_attribute()
    {
        using var t = new TempDir().WithBase("""{ "A": "x" }""").WithDescriptor("""{ "fields": { "A": { "label": "Feld A", "options": "x,y" } } }""");
        var doc = t.Load();
        var f = doc.Find("A")!;
        Assert.Equal("Feld A", f.Label);
        Assert.False(f.HasOptions);
        Assert.Contains(doc.Warnings, w => w.Contains("A.options"));
    }

    [Fact]
    public void Validate_reports_a_default_outside_the_options()
    {
        using var t = new TempDir()
            .WithBase("""{ "Audio": { "Mode": "stereo" } }""")
            .WithDescriptor("""{ "fields": { "Audio:Mode": { "options": ["mic", "mix"] } } }""");
        var result = ConfigValidation.Run(t.Options);
        Assert.Equal(ExitCodes.ValidationFailed, result.ExitCode);
        Assert.Contains(result.Problems, p => p.StartsWith("Basis:") && p.Contains("stereo") && p.Contains("Auswahl"));
    }

    [Fact]
    public void Validate_only_hints_at_an_unknown_user_value()
    {
        using var t = Make("""{ "Audio": { "Mode": "mixed" } }""");
        var result = ConfigValidation.Run(t.Options);
        Assert.Equal(ExitCodes.Ok, result.ExitCode);
        Assert.Contains(result.Hints!, h => h.Contains("mixed") && h.Contains("Auswahl"));
    }

    [Fact]
    public void TestApp_sample_has_working_options()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "samples", "testapp");
        var options = new ConfigEditorOptions
        {
            DescriptorPath = Path.GetFullPath(Path.Combine(dir, "TestApp.editor.json")),
            UserPath = Path.Combine(Path.GetTempPath(), "jce-tests", Guid.NewGuid().ToString("N"), "user.json"),
            MachinePath = Path.Combine(Path.GetTempPath(), "jce-tests", Guid.NewGuid().ToString("N"), "machine.json"),
        };
        var doc = ConfigDocument.Load(options);
        Assert.Equal("When a value changes", doc.Find("Runtime:RestartBehavior")!.SelectedOption!.Label);
        Assert.Equal("automatic", doc.Find("General:Mode")!.SelectedOption!.Label);
        Assert.Equal("Info", doc.Find("Runtime:LogLevel")!.SelectedOption!.Label);
        Assert.Equal(ExitCodes.Ok, ConfigValidation.Run(options).ExitCode);
    }
}
