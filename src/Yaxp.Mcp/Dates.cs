using System.Globalization;
using ModelContextProtocol;

namespace Yaxp.Mcp;

internal static class Dates
{
    // Tools take dates as text: with a DateOnly parameter the client would only get a generic error for a wrong format.
    public static DateOnly? Parse(string? text) =>
        text is null ? null
        : DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date
        : throw new McpException($"'{text}' is not a date in the form yyyy-MM-dd.");
}
