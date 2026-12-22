using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Xbrl.Core;

public sealed partial record XbrlConfig
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static XbrlConfig Load(string path) => Parse(File.ReadAllText(path));

    public static XbrlConfig Parse(string json)
    {
        XbrlConfig config;
        try
        {
            // Unlike JsonSerializer, JsonDocument names the duplicate property.
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            config = document.Deserialize<XbrlConfig>(Options) ?? throw new XbrlConfigException("The configuration is empty.");
        }
        catch (JsonException e)
        {
            throw new XbrlConfigException($"Invalid JSON configuration: {e.Message}", e);
        }

        config.Validate();
        return config;
    }

    private void Validate()
    {
        if (Profiles.Count == 0) throw new XbrlConfigException("At least one profile is required.");

        if (Profiles.Any(p => p is null)) throw new XbrlConfigException("A profile is null.");

        if (Profiles.GroupBy(p => p.Id).FirstOrDefault(g => g.Count() > 1) is { } duplicate)
            throw new XbrlConfigException($"Duplicate profile: '{duplicate.Key}'.");

        foreach (var profile in Profiles)
        {
            if (profile.Match.Taxonomy is null && profile.Match.Namespaces.Count == 0)
                throw new XbrlConfigException($"Profile '{profile.Id}': match requires taxonomy or namespaces.");

            foreach (var (alias, rule) in profile.Extract)
            {
                if (!AliasPattern().IsMatch(alias))
                    throw new XbrlConfigException($"Profile '{profile.Id}': invalid alias '{alias}' (use letters, digits and _, not starting with a digit).");
                if (rule is null)
                    throw new XbrlConfigException($"Profile '{profile.Id}': rule '{alias}' is null.");
            }
        }

        foreach (var (container, fields) in Mapping)
        {
            if (fields is null) throw new XbrlConfigException($"Container '{container}' is null.");
            foreach (var (field, expression) in fields)
                if (expression is null) throw new XbrlConfigException($"The expression for {container}.{field} is null.");
        }
    }

    [GeneratedRegex(@"^[\p{L}_][\p{L}\p{Nd}_]*\z")]
    private static partial Regex AliasPattern();
}
