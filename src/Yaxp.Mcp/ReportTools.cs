using System.ComponentModel;
using System.Text.RegularExpressions;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Yaxp.Extraction;

namespace Yaxp.Mcp;

/// <summary>Tools that explore a report without a configuration.</summary>
[McpServerToolType]
internal sealed partial class ReportTools
{
    private const int MaxPeriods = 20;
    private const int MaxFacts = 200;
    private const int MaxValueLength = 300;

    public sealed record PeriodSummary(
        [property: Description("First day; null for a point in time.")] DateOnly? Start,
        DateOnly LastDay,
        int FactCount);

    public sealed record ReportDescription(
        string DocumentType,
        IReadOnlyList<string> Taxonomy,
        [property: Description("Prefix -> namespace URI, as declared by the report.")] IReadOnlyDictionary<string, string> Namespaces,
        int FactCount,
        int PeriodCount,
        [property: Description("The periods with the most facts, at most 20.")] IReadOnlyList<PeriodSummary> Periods);

    public sealed record FoundFact(
        string Id,
        string Concept,
        string? Value,
        [property: Description("First day; null for a point in time.")] DateOnly? Start,
        DateOnly? LastDay,
        string? Unit,
        [property: Description("Empty for totals.")] IReadOnlyDictionary<string, string?> Dimensions);

    public sealed record FoundFacts(
        [property: Description("All the matching facts, including those left out by the limit.")] int MatchCount,
        IReadOnlyList<FoundFact> Facts);

    [McpServerTool(Name = "describe_report", Title = "Describe report", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Describes an xBRL-JSON report: format and taxonomy version, namespaces, number of facts and periods covered. Start here with an unknown report: these are the values a yaxp profile must match.")]
    public static ReportDescription DescribeReport([Description("Path of a local xBRL-JSON file.")] string reportPath)
    {
        var document = ReadReport(reportPath);
        var periods = document.Facts
            .Where(f => f.Period is not null)
            .GroupBy(f => f.Period!)
            .Select(g => new PeriodSummary(FirstDay(g.Key), g.Key.LastDay, g.Count()))
            .OrderByDescending(p => p.FactCount).ThenByDescending(p => p.LastDay)
            .ToList();

        return new ReportDescription(
            document.DocumentType, document.Taxonomy, document.Namespaces, document.Facts.Count, periods.Count, [.. periods.Take(MaxPeriods)]);
    }

    [McpServerTool(Name = "find_facts", Title = "Find facts", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Searches the facts of an xBRL-JSON report. Filters are combined and ignore case. Names use the report's own prefixes, listed by describe_report. Values longer than 300 characters are shortened.")]
    public static FoundFacts FindFacts(
        [Description("Path of a local xBRL-JSON file.")] string reportPath,
        [Description("Part of the concept name, e.g. 'Revenue' or 'ifrs-full:Revenue'.")] string? concept = null,
        [Description("Last day of the period, or the day of a point-in-time value, as yyyy-MM-dd.")] string? lastDay = null,
        [Description("Part of the name of a dimension or of its member.")] string? dimension = null,
        [Description("Only facts without dimensions, normally the totals.")] bool totalsOnly = false,
        [Description("Maximum number of facts returned, from 1 to 200.")] int limit = 20)
    {
        if (limit is < 1 or > MaxFacts) throw new McpException($"limit must be between 1 and {MaxFacts}.");

        var day = Dates.Parse(lastDay);
        var document = ReadReport(reportPath);
        var prefixes = document.Namespaces.GroupBy(n => n.Value).ToDictionary(g => g.Key, g => g.First().Key);
        string Short(string name) => ExpandedNamespace().Replace(name, m => prefixes.TryGetValue(m.Groups[1].Value, out var prefix) ? prefix + ":" : m.Value);
        bool Contains(string? name, string part) => name is not null && Short(name).Contains(part, StringComparison.OrdinalIgnoreCase);

        var matches = document.Facts.Where(f =>
            (concept is null || Contains(f.Concept, concept))
            && (day is null || f.Period?.LastDay == day)
            && (dimension is null || f.Dimensions.Any(d => Contains(d.Key, dimension) || Contains(d.Value, dimension)))
            && (!totalsOnly || f.Dimensions.Count == 0)).ToList();

        return new FoundFacts(matches.Count, [.. matches.Take(limit).Select(f => new FoundFact(
            f.Id,
            Short(f.Concept),
            Shorten(f.Value),
            FirstDay(f.Period),
            f.Period?.LastDay,
            f.Unit is null ? null : Short(f.Unit),
            f.Dimensions.ToDictionary(d => Short(d.Key), d => d.Value is null ? null : Shorten(Short(d.Value)))))]);
    }

    private static XbrlDocument ReadReport(string path)
    {
        try
        {
            return Files.Read(path, XbrlDocument.Parse);
        }
        catch (XbrlFormatException e)
        {
            throw new McpException(e.Message, e);
        }
    }

    private static DateOnly? FirstDay(Period? period) => period?.Start is { } start ? DateOnly.FromDateTime(start) : null;

    private static string? Shorten(string? text) =>
        text is null || text.Length <= MaxValueLength ? text : $"{text[..MaxValueLength]}… ({text.Length} characters)";

    [GeneratedRegex(@"\{([^}]*)\}")]
    private static partial Regex ExpandedNamespace();
}
