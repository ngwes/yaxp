using System.Text.RegularExpressions;

namespace Yaxp.Extraction;

/// <summary>Replaces prefixes with their namespace, in the form {uri}name.</summary>
internal static partial class QNames
{
    /// <summary>Expands a QName; null if the prefix is missing or undeclared.</summary>
    public static string? Expand(string name, IReadOnlyDictionary<string, string> namespaces)
    {
        var colon = name.IndexOf(':');
        return colon > 0 && namespaces.TryGetValue(name[..colon], out var uri) ? $"{{{uri}}}{name[(colon + 1)..]}" : null;
    }

    /// <summary>Expands every QName in a unit such as iso4217:EUR/xbrli:shares.</summary>
    public static string? ExpandUnit(string unit, IReadOnlyDictionary<string, string> namespaces)
    {
        var valid = true;
        var expanded = UnitPart().Replace(unit, m =>
        {
            var name = Expand(m.Value, namespaces);
            valid &= name is not null;
            return name ?? "";
        });
        return valid ? expanded : null;
    }

    [GeneratedRegex(@"[^*/()]+")]
    private static partial Regex UnitPart();
}
