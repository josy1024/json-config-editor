using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace JsonConfigEditor.Core;

/// <summary>Typ und Label aus Key und Wert erraten, wenn der Descriptor nichts sagt. Reine Regeln.</summary>
internal static partial class FieldDetector
{
    internal static FieldKind Detect(string key, JsonNode? v)
    {
        if (v is JsonArray) return FieldKind.Array;
        if (v is JsonObject) return FieldKind.Object;
        if (v is null) return LooksLikePathKey(key) ? FieldKind.Path : FieldKind.String;
        return v.GetValueKind() switch
        {
            JsonValueKind.True or JsonValueKind.False => FieldKind.Bool,
            JsonValueKind.Number => v.ToJsonString().IndexOfAny(['.', 'e', 'E']) >= 0 ? FieldKind.Number : FieldKind.Int,
            JsonValueKind.String => LooksLikePath(key, v.GetValue<string>()) ? FieldKind.Path : FieldKind.String,
            _ => FieldKind.String,
        };
    }

    internal static bool LooksLikePathKey(string key)
    {
        var leaf = key[(key.LastIndexOf(':') + 1)..];
        return PathKeySuffix().IsMatch(leaf);
    }

    internal static bool LooksLikePath(string key, string value) =>
        !Url().IsMatch(value) // https://…, ftp://… sind Adressen, keine Pfade
        && (LooksLikePathKey(key)
        || value.Contains('\\') || value.Contains('/')
        || EnvVar().IsMatch(value) || PowerShellVar().IsMatch(value)
        || DriveLetter().IsMatch(value));

    [GeneratedRegex(@"^\s*[A-Za-z][A-Za-z0-9+.-]+://")]
    private static partial Regex Url();

    [GeneratedRegex("(Path|Dir|Directory|Folder|File)$", RegexOptions.IgnoreCase)]
    private static partial Regex PathKeySuffix();

    [GeneratedRegex("%[A-Za-z_][A-Za-z0-9_()]*%")]
    private static partial Regex EnvVar();

    [GeneratedRegex(@"\$env:[A-Za-z_][A-Za-z0-9_]*|\$\{[A-Za-z_][A-Za-z0-9_]*\}", RegexOptions.IgnoreCase)]
    private static partial Regex PowerShellVar();

    [GeneratedRegex(@"^[A-Za-z]:([\\/]|$)")]
    private static partial Regex DriveLetter();

    internal static string MakeLabel(string key, string section)
    {
        var parts = key.Split(':');
        var rest = section is ConfigSection.GeneralName or ConfigSection.OtherName || parts.Length == 1
            ? parts
            : parts[1..];
        return string.Join(" › ", rest.Select(SplitCamel));
    }

    internal static string SplitCamel(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (i > 0 && char.IsUpper(c) && (char.IsLower(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1]) && char.IsUpper(s[i - 1]))))
                sb.Append(' ');
            sb.Append(c == '_' ? ' ' : c);
        }
        return sb.ToString();
    }
}
