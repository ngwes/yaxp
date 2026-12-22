namespace Xbrl.Core;

public enum ValueKind { Number, Text }

public enum PeriodKind { Current, Previous }

public sealed partial record XbrlConfig
{
    public required IReadOnlyList<Profile> Profiles { get; init; }

    /// <summary>Container -> field -> expression.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Mapping { get; init; }
}

public sealed record Profile
{
    public required string Id { get; init; }
    public required ProfileMatch Match { get; init; }

    /// <summary>Prefixes used in this profile, independent of those in the document.</summary>
    public IReadOnlyDictionary<string, string> Namespaces { get; init; } = new Dictionary<string, string>();

    /// <summary>Alias -> extraction rule.</summary>
    public required IReadOnlyDictionary<string, ExtractRule> Extract { get; init; }
}

public sealed record ProfileMatch
{
    public required string DocumentType { get; init; }

    /// <summary>URL that must appear in documentInfo.taxonomy.</summary>
    public string? Taxonomy { get; init; }

    /// <summary>Namespace URIs that the document must declare, all of them.</summary>
    public IReadOnlyList<string> Namespaces { get; init; } = [];
}

public sealed record ExtractRule
{
    public required string Concept { get; init; }
    public required ValueKind Type { get; init; }
    public PeriodKind Period { get; init; } = PeriodKind.Current;
    public string? Unit { get; init; }
    public IReadOnlyDictionary<string, string> Dimensions { get; init; } = new Dictionary<string, string>();
    public bool Required { get; init; }
}
