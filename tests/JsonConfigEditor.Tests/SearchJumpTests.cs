using JsonConfigEditor.App;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Tests;

/// <summary>Sprung von außen: --section und --search (SPEC "Sprung zu einem Feld").</summary>
[Collection("SingleInstance")] // nicht parallel: SingleInstance.Timeout gilt für alle Tests
public class SearchJumpTests
{
    // ---------------------------------------------------------------- Parameter

    [Theory]
    [InlineData("Latency", "Latency")]
    [InlineData("  Mic loop offset ", "Mic loop offset")]
    [InlineData("", null)]
    [InlineData("  ", null)]
    public void Search_parameter_is_read(string value, string? expected)
    {
        var c = CommandLine.Parse(["--section", "Audio", "--search", value]);
        Assert.Equal(expected, c.Options.InitialSearch);
        Assert.Equal("Audio", c.Options.InitialSection);
    }

    [Fact]
    public void Search_text_with_dashes_needs_the_equals_form()
    {
        Assert.Equal("--x=1", CommandLine.Parse(["--search=--x=1"]).Options.InitialSearch);
        var ex = Assert.Throws<ConfigEditorException>(() => CommandLine.Parse(["--search", "--readonly"]));
        Assert.Equal(ExitCodes.BadArguments, ex.ExitCode);
    }

    // ---------------------------------------------------------------- Nachricht an den offenen Editor

    [Theory]
    [InlineData("Audio", "Latency", "Audio\t\nLatency\n")]
    [InlineData(null, "Latency", "\t\nLatency\n")]
    [InlineData("Audio", null, "Audio\n")] // wie bis 0.4.6
    [InlineData("Audio", " ", "Audio\n")]
    [InlineData(null, null, "\n")]
    [InlineData("Audio\t", "a\tb\r\nc", "Audio\t\na b  c\n")]
    public void Message_format(string? section, string? search, string expected) =>
        Assert.Equal(expected, SingleInstance.Request(section, search));

    [Fact]
    public void Editor_up_to_0_4_6_still_gets_the_section()
    {
        // so liest der alte Editor: nur die erste Zeile, dann Trim
        using var r = new StringReader(SingleInstance.Request("Audio", "Latency"));
        Assert.Equal("Audio", r.ReadLine()!.Trim());
    }

    [Theory]
    [InlineData("Audio", "Größe › Länge")]
    [InlineData(null, "Latency")]
    [InlineData("Audio", null)]
    [InlineData(null, null)]
    public void Open_editor_receives_section_and_search(string? section, string? search)
    {
        var file = Path.Combine(Path.GetTempPath(), $"jce-si-{Guid.NewGuid():N}.json");
        using var first = SingleInstance.TryAcquire(file, null, out _);
        (string?, string?) got = ("?", "?");
        first!.Listen((s, q) => { got = (s, q); return true; });

        Assert.Null(SingleInstance.TryAcquire(file, section, search, out var problem));
        Assert.Null(problem);
        Assert.Equal((section, search), got);
    }

    // ---------------------------------------------------------------- welches Feld ist gemeint

    private static ConfigField F(string key, string label, bool advanced = false, bool favorite = false) =>
        new() { Key = key, Section = key.Split(':')[0], Label = label, Advanced = advanced, IsFavorite = favorite };

    [Fact]
    public void Exact_name_wins_over_other_hits()
    {
        var latency = F("Audio:LatencyMs", "Latency");
        ConfigField[] hits = [F("Audio:MicOffsetMs", "Mic loop offset"), latency];
        Assert.Same(latency, FieldJump.Pick(hits, " latency ", null));
        Assert.Same(latency, FieldJump.Pick(hits, "audio:latencyms", null));
    }

    [Fact]
    public void Same_name_in_two_sections_needs_the_section()
    {
        var a = F("Main:Volume", "Volume");
        var b = F("Drums:Volume", "Volume");
        Assert.Same(b, FieldJump.Pick([a, b], "Volume", "drums"));
        Assert.Null(FieldJump.Pick([a, b], "Volume", null));
        Assert.Null(FieldJump.Pick([a, b], "Volume", "Audio"));
    }

    [Fact]
    public void Without_exact_name_only_a_single_hit_counts()
    {
        var a = F("Audio:LatencyMs", "Latency");
        Assert.Same(a, FieldJump.Pick([a], "laten", null));
        Assert.Null(FieldJump.Pick([a, F("Audio:X", "Late")], "lat", null));
        Assert.Null(FieldJump.Pick([], "gibtsnicht", null));
    }

    [Fact]
    public void Advanced_is_switched_on_only_when_needed()
    {
        var normal = F("Midi:A", "A");
        var advanced = F("Midi:B", "B", advanced: true);
        var starred = F("Midi:C", "C", advanced: true, favorite: true);
        Assert.True(FieldJump.NeedsAdvanced([normal, advanced], advanced));
        Assert.False(FieldJump.NeedsAdvanced([normal, advanced], normal));
        Assert.False(FieldJump.NeedsAdvanced([starred], starred));
        Assert.True(FieldJump.NeedsAdvanced([advanced, advanced], null));
        Assert.False(FieldJump.NeedsAdvanced([normal, advanced], null));
        Assert.False(FieldJump.NeedsAdvanced([], null));
    }
}
