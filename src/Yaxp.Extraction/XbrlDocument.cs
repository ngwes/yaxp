using System.Globalization;
using System.Text.Json;

namespace Yaxp.Extraction;

/// <summary>A period with an exclusive end; Start is null for instants.</summary>
public sealed record Period(DateTime? Start, DateTime End)
{
    /// <summary>The last day included in the period: 31/12/2025 when End is 2026-01-01T00:00:00.</summary>
    public DateOnly LastDay => DateOnly.FromDateTime(End.AddTicks(-1));
}

/// <summary>A fact with all names expanded to {uri}name.</summary>
/// <param name="Value">The value as written in the document; null for nil facts.</param>
/// <param name="Dimensions">Taxonomy-defined dimensions only; empty for totals.</param>
public sealed record Fact(string Id, string Concept, string? Value, Period? Period, string? Unit, IReadOnlyDictionary<string, string?> Dimensions);

/// <summary>Read-only view of an xBRL-JSON document, for exploring it without a configuration.</summary>
/// <param name="Namespaces">Prefix -> URI, as declared by the document.</param>
public sealed record XbrlDocument(string DocumentType, IReadOnlyList<string> Taxonomy, IReadOnlyDictionary<string, string> Namespaces, IReadOnlyList<Fact> Facts)
{
    private static readonly HashSet<string> CoreDimensions = ["concept", "entity", "period", "unit", "language", "noteId"];

    /// <exception cref="XbrlFormatException">The document is not readable.</exception>
    public static XbrlDocument Parse(Stream json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var info = document.RootElement.GetProperty("documentInfo");
            var namespaces = info.TryGetProperty("namespaces", out var ns)
                ? ns.EnumerateObject().ToDictionary(p => p.Name, p => Text(p.Value))
                : [];

            return new XbrlDocument(
                Text(info.GetProperty("documentType")),
                info.TryGetProperty("taxonomy", out var taxonomy) ? [.. taxonomy.EnumerateArray().Select(Text)] : [],
                namespaces,
                document.RootElement.TryGetProperty("facts", out var facts)
                    ? [.. facts.EnumerateObject().Select(f => ReadFact(f, namespaces))]
                    : []);
        }
        // JsonElement reports missing properties and wrong types with these exceptions.
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new XbrlFormatException($"Invalid xBRL-JSON document: {e.Message}", e);
        }
    }

    private static Fact ReadFact(JsonProperty property, IReadOnlyDictionary<string, string> namespaces)
    {
        var id = property.Name;
        var dimensions = property.Value.GetProperty("dimensions");
        var concept = Text(dimensions.GetProperty("concept"));
        var unit = dimensions.TryGetProperty("unit", out var u) ? Text(u) : null;

        return new Fact(
            id,
            QNames.Expand(concept, namespaces) ?? throw Undeclared(id, concept),
            property.Value.GetProperty("value").GetString(),
            dimensions.TryGetProperty("period", out var period) ? ReadPeriod(id, Text(period)) : null,
            unit is null ? null : QNames.ExpandUnit(unit, namespaces) ?? throw Undeclared(id, unit),
            dimensions.EnumerateObject()
                .Where(d => !CoreDimensions.Contains(d.Name))
                .ToDictionary(
                    d => QNames.Expand(d.Name, namespaces) ?? throw Undeclared(id, d.Name),
                    // A typed dimension may hold free text: keep it as is.
                    d => d.Value.GetString() is { } v ? QNames.Expand(v, namespaces) ?? v : null));
    }

    private static Period ReadPeriod(string factId, string text)
    {
        var parts = text.Split('/');
        var dates = new List<DateTime>();
        foreach (var part in parts)
            if (part.Contains('T') && DateTimeOffset.TryParse(part, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                dates.Add(date.DateTime);

        return (parts.Length, dates.Count) switch
        {
            (1, 1) => new Period(null, dates[0]),
            (2, 2) => new Period(dates[0], dates[1]),
            _ => throw new XbrlFormatException($"Fact '{factId}': invalid period '{text}'."),
        };
    }

    private static string Text(JsonElement element) => element.GetString() ?? throw new InvalidOperationException("null where a string is required.");

    private static XbrlFormatException Undeclared(string factId, string name) => new($"Fact '{factId}': undeclared prefix in '{name}'.");
}
