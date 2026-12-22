namespace Xbrl.Core;

/// <summary>An extracted value; missing when the property for its kind is null.</summary>
public sealed record ExtractedValue
{
    public ValueKind Kind { get; }
    public decimal? Number { get; }
    public string? Text { get; }

    private ExtractedValue(ValueKind kind, decimal? number, string? text) => (Kind, Number, Text) = (kind, number, text);

    public static ExtractedValue OfNumber(decimal? value) => new(ValueKind.Number, value, null);
    public static ExtractedValue OfText(string? value) => new(ValueKind.Text, null, value);
}
