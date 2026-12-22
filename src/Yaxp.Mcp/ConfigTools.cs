using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Yaxp.Core;
using Yaxp.Extraction;
using Yaxp.Mapping;

namespace Yaxp.Mcp;

/// <summary>Tools that work with a yaxp configuration.</summary>
[McpServerToolType]
internal sealed class ConfigTools
{
    public sealed record ConfigCheck(bool Valid, IReadOnlyList<string> Errors);

    public sealed record ProcessedReport(
        string ProfileId,
        [property: Description("Closing date used as the current period.")] DateOnly ReportDate,
        [property: Description("Container -> field -> value.")] IReadOnlyDictionary<string, IReadOnlyDictionary<string, object?>> Containers,
        [property: Description("Fields that could not be calculated; their value is null.")] IReadOnlyList<FieldError> Errors);

    [McpServerTool(Name = "check_config", Title = "Check configuration", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Checks a yaxp configuration file, without a report, and explains what is wrong with it. The format is documented at https://ngwes.github.io/yaxp/.")]
    public static ConfigCheck CheckConfig([Description("Path of a local yaxp JSON configuration.")] string configPath)
    {
        YaxpConfig config;
        try
        {
            config = Files.ReadConfig(configPath);
        }
        catch (YaxpConfigException e)
        {
            return new ConfigCheck(false, [e.Message]);
        }

        // The two modules validate different parts: report the mistakes of both.
        var errors = new List<string>();
        foreach (Action check in new Action[] { () => _ = new Extractor(config), () => _ = new Mapper(config) })
        {
            try
            {
                check();
            }
            catch (YaxpConfigException e)
            {
                errors.Add(e.Message);
            }
        }
        return new ConfigCheck(errors.Count == 0, errors);
    }

    [McpServerTool(Name = "process_report", Title = "Process report", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Applies a yaxp configuration to an xBRL-JSON report and returns the filled containers.")]
    public static ProcessedReport ProcessReport(
        [Description("Path of a local xBRL-JSON file.")] string reportPath,
        [Description("Path of a local yaxp JSON configuration.")] string configPath,
        [Description("Closing date, as yyyy-MM-dd. Defaults to the latest one among the configured concepts.")] string? reportDate = null)
    {
        var date = Dates.Parse(reportDate);
        try
        {
            var config = Files.ReadConfig(configPath);
            var extractor = new Extractor(config);
            var mapper = new Mapper(config);

            var extraction = Files.Read(reportPath, stream => extractor.Extract(stream, date));
            var mapping = mapper.Map(extraction.Values);
            return new ProcessedReport(extraction.ProfileId, extraction.ReportDate, mapping.Containers, mapping.Errors);
        }
        catch (Exception e) when (e is YaxpConfigException or XbrlFormatException or ExtractionException)
        {
            throw new McpException(e.Message, e);
        }
    }
}
