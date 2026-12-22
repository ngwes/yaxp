using System.Globalization;
using Yaxp.Core;

namespace Yaxp.Extraction;

/// <param name="ReportDate">Closing date used as the current period.</param>
public sealed record ExtractionResult(string ProfileId, DateOnly ReportDate, IReadOnlyDictionary<string, ExtractedValue> Values);

/// <summary>Chooses the profile that fits the document and extracts the configured values. Reusable and thread-safe.</summary>
public sealed class Extractor
{
    // Real fiscal years are not always 365 days: leap years, whole weeks, dates reported with an extra day.
    private const int MinYearDays = 350;
    private const int MaxYearDays = 380;

    private static readonly Dictionary<string, string> StandardNamespaces = new()
    {
        ["iso4217"] = "http://www.xbrl.org/2003/iso4217",
        ["xbrli"] = "http://www.xbrl.org/2003/instance",
        ["utr"] = "http://www.xbrl.org/2009/utr",
    };

    private sealed record Rule(string Alias, ExtractRule Source, string Concept, string? Unit, IReadOnlyDictionary<string, string?> Dimensions);

    private readonly IReadOnlyList<(Profile Profile, IReadOnlyList<Rule> Rules)> _profiles;

    /// <exception cref="YaxpConfigException">A name uses an undeclared prefix.</exception>
    public Extractor(YaxpConfig config) => _profiles = [.. config.Profiles.Select(p => (p, Resolve(p)))];

    /// <param name="reportDate">Closing date; defaults to the latest one among the configured facts.</param>
    /// <exception cref="XbrlFormatException">The document is not readable.</exception>
    /// <exception cref="ExtractionException">Unknown version, or values that are conflicting, invalid, or required but missing.</exception>
    public ExtractionResult Extract(Stream json, DateOnly? reportDate = null)
    {
        var document = XbrlDocument.Parse(json);
        var (profile, rules) = SelectProfile(document);

        var concepts = rules.Select(r => r.Concept).ToHashSet();
        var dated = document.Facts.Where(f => IsInstantOrYear(f.Period)).ToList();
        var facts = dated.Where(f => concepts.Contains(f.Concept)).ToLookup(f => f.Concept);
        var end = reportDate?.AddDays(1).ToDateTime(TimeOnly.MinValue)
            ?? facts.SelectMany(g => g).Max(f => (DateTime?)f.Period!.End)
            ?? dated.Max(f => (DateTime?)f.Period!.End)
            ?? throw new ExtractionException(["The document has no year-long or point-in-time facts: the closing date cannot be determined."]);

        var errors = new List<string>();
        var values = rules.ToDictionary(r => r.Alias, r => Select(r, facts[r.Concept], end, errors));
        if (errors.Count > 0) throw new ExtractionException(errors);

        return new ExtractionResult(profile.Id, DateOnly.FromDateTime(end.AddTicks(-1)), values);
    }

    private (Profile Profile, IReadOnlyList<Rule> Rules) SelectProfile(XbrlDocument document)
    {
        var declared = document.Namespaces.Values.ToHashSet();
        var matches = _profiles.Where(p =>
            p.Profile.Match.DocumentType == document.DocumentType
            && (p.Profile.Match.Taxonomy is not { } taxonomy || document.Taxonomy.Contains(taxonomy))
            && p.Profile.Match.Namespaces.All(declared.Contains)).ToList();

        return matches.Count switch
        {
            1 => matches[0],
            0 => throw new ExtractionException([
                $"Unknown version. documentType: {document.DocumentType}; taxonomy: {string.Join(", ", document.Taxonomy)}; namespaces: {string.Join(", ", declared)}."]),
            _ => throw new ExtractionException([$"Several profiles match the document: {string.Join(", ", matches.Select(m => m.Profile.Id))}."]),
        };
    }

    private static ExtractedValue Select(Rule rule, IEnumerable<Fact> facts, DateTime currentEnd, List<string> errors)
    {
        var end = rule.Source.Period == PeriodKind.Current ? currentEnd : currentEnd.AddYears(-1);
        var candidates = facts.Where(f =>
            f.Period!.End == end
            && (rule.Unit is null || f.Unit == rule.Unit)
            && f.Dimensions.Count == rule.Dimensions.Count
            && rule.Dimensions.All(d => f.Dimensions.TryGetValue(d.Key, out var member) && member == d.Value)).ToList();

        var values = new HashSet<ExtractedValue>();
        foreach (var fact in candidates)
        {
            if (rule.Source.Type == ValueKind.Text)
                values.Add(ExtractedValue.OfText(fact.Value));
            else if (fact.Value is null)
                values.Add(ExtractedValue.OfNumber(null));
            else if (decimal.TryParse(fact.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                values.Add(ExtractedValue.OfNumber(number));
            else
            {
                errors.Add($"'{rule.Alias}': fact {fact.Id} is not a valid number: '{Shorten(fact.Value)}'.");
                return ExtractedValue.OfNumber(null);
            }
        }

        var empty = rule.Source.Type == ValueKind.Text ? ExtractedValue.OfText(null) : ExtractedValue.OfNumber(null);
        if (values.Count > 1)
        {
            errors.Add($"'{rule.Alias}': conflicting values for {rule.Source.Concept} in facts {string.Join(", ", candidates.Select(f => f.Id))}.");
            return empty;
        }

        var value = values.SingleOrDefault() ?? empty;
        if (rule.Source.Required && value == empty)
            errors.Add($"'{rule.Alias}': required value is missing ({rule.Source.Concept}).");
        return value;
    }

    private static bool IsInstantOrYear(Period? period) =>
        period is not null && (period.Start is not { } start || (period.End - start).TotalDays is >= MinYearDays and <= MaxYearDays);

    private static string Shorten(string text) => text.Length <= 50 ? text : text[..50] + "…";

    private static IReadOnlyList<Rule> Resolve(Profile profile)
    {
        var namespaces = new Dictionary<string, string>(StandardNamespaces);
        foreach (var (prefix, uri) in profile.Namespaces) namespaces[prefix] = uri;

        return [.. profile.Extract.Select(e =>
        {
            string Known(string? expanded, string name) => expanded
                ?? throw new YaxpConfigException($"Profile '{profile.Id}', alias '{e.Key}': undeclared prefix in '{name}'.");

            var rule = e.Value;
            return new Rule(
                e.Key,
                rule,
                Known(QNames.Expand(rule.Concept, namespaces), rule.Concept),
                rule.Unit is null ? null : Known(QNames.ExpandUnit(rule.Unit, namespaces), rule.Unit),
                rule.Dimensions.ToDictionary(
                    d => Known(QNames.Expand(d.Key, namespaces), d.Key),
                    d => (string?)(QNames.Expand(d.Value, namespaces) ?? d.Value)));
        })];
    }
}
