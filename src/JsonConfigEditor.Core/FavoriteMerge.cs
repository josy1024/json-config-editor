namespace JsonConfigEditor.Core;

/// <summary>Mischt die eigenen Favoriten mit denen aus dem Descriptor. Reine Regel.</summary>
internal static class FavoriteMerge
{
    /// <summary>
    /// Eigene Favoriten gewinnen. Hat die App im Descriptor später einen Favoriten dazugenommen, den es beim Speichern
    /// der eigenen Liste noch nicht gab, kommt er trotzdem dazu (an seiner Stelle aus dem Descriptor).
    /// Was der User selbst abgewählt hat, bleibt weg. Alte Dateien ohne Merker: alle fehlenden Descriptor-Favoriten kommen dazu.
    /// </summary>
    public static List<string> Effective(IReadOnlyList<string>? user, IReadOnlyList<string>? known, IReadOnlyList<string> descriptor)
    {
        if (user == null) return descriptor.ToList();
        var result = user.ToList();
        var have = new HashSet<string>(result, StringComparer.OrdinalIgnoreCase);
        var knownSet = new HashSet<string>(known ?? [], StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < descriptor.Count; i++)
        {
            var key = descriptor[i];
            if (have.Contains(key) || knownSet.Contains(key)) continue;
            // Position: hinter dem letzten Descriptor-Vorgänger, der in der eigenen Liste steht, sonst ganz vorne
            var at = 0;
            for (var j = i - 1; j >= 0; j--)
            {
                var idx = result.FindIndex(k => string.Equals(k, descriptor[j], StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) { at = idx + 1; break; }
            }
            result.Insert(at, key);
            have.Add(key);
        }
        return result;
    }
}
