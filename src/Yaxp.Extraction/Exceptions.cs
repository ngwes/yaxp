namespace Yaxp.Extraction;

/// <summary>The document is not readable xBRL-JSON.</summary>
public sealed class XbrlFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The document is readable, but the configuration cannot be applied to it without errors.</summary>
public sealed class ExtractionException(IReadOnlyList<string> errors) : Exception(string.Join(Environment.NewLine, errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
