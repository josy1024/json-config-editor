using System.Text.RegularExpressions;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Tests;

/// <summary>Neues Attribut in <see cref="FieldDescriptor"/>? Diese Tests sagen, was noch fehlt.</summary>
public class DescriptorAttributeTests
{
    public static TheoryData<string> Attributes => new(typeof(FieldDescriptor).GetProperties().Select(p => p.Name).Where(n => n != nameof(FieldDescriptor.Extra)));

    [Theory]
    [MemberData(nameof(Attributes))]
    public void Kommt_am_Feld_an(string attribute) =>
        Assert.True(DescriptorApplier.Special.Contains(attribute) || DescriptorApplier.Simple.Any(p => p.From.Name == attribute),
            $"{attribute}: gleichnamige Eigenschaft mit gleichem Typ in ConfigField anlegen, oder eine eigene Regel in DescriptorApplier samt Eintrag in Special.");

    [Theory]
    [MemberData(nameof(Attributes))]
    public void Steht_in_der_Doku(string attribute)
    {
        foreach (var file in new[] { "README.md", Path.Combine("docs", "SPEC.md") })
            Assert.True(Regex.IsMatch(File.ReadAllText(Path.Combine(Repo, file)), $"`{attribute}`", RegexOptions.IgnoreCase), $"{attribute} fehlt in {file}.");
    }

    [Fact]
    public void Einfache_Attribute_uebernehmen_den_Wert_und_lassen_Fehlendes_stehen()
    {
        var field = new ConfigField { Key = "A:B", Section = "A", Label = "aus dem Key", ExpandEnv = true };
        DescriptorApplier.Apply(field, new FieldDescriptor { Unit = "s", Min = 2, Hidden = true, ExpandEnv = false }, []);
        Assert.Equal(("s", 2d, true, false), (field.Unit, field.Min, field.Hidden, field.ExpandEnv));
        Assert.Equal("aus dem Key", field.Label);
        Assert.Null(field.Max);
        Assert.False(field.Advanced);
    }

    private static string Repo
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "JsonConfigEditor.sln"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Repo-Ordner nicht gefunden.");
        }
    }
}
