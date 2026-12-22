using System.Text;

namespace Yaxp.Extraction.Tests;

public class XbrlDocumentTests
{
    private const string Json = """
        {
          "documentInfo": {
            "documentType": "https://xbrl.org/2021/xbrl-json",
            "namespaces": { "t": "https://e/t", "iso4217": "http://www.xbrl.org/2003/iso4217" },
            "taxonomy": ["https://e/t.xsd"]
          },
          "facts": {
            "f1": {
              "value": "5",
              "dimensions": { "concept": "t:Revenue", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00", "unit": "iso4217:EUR", "t:Axis": "t:Italy" }
            },
            "f2": { "value": null, "dimensions": { "concept": "t:Assets", "period": "2026-01-01T00:00:00" } }
          }
        }
        """;

    private static XbrlDocument Document => XbrlDocument.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)));

    [Fact]
    public void Exposes_document_information()
    {
        Assert.Equal("https://xbrl.org/2021/xbrl-json", Document.DocumentType);
        Assert.Equal(["https://e/t.xsd"], Document.Taxonomy);
        Assert.Equal("https://e/t", Document.Namespaces["t"]);
    }

    [Fact]
    public void Exposes_facts_with_expanded_names()
    {
        var fact = Document.Facts[0];

        Assert.Equal("f1", fact.Id);
        Assert.Equal("{https://e/t}Revenue", fact.Concept);
        Assert.Equal("5", fact.Value);
        Assert.Equal("{http://www.xbrl.org/2003/iso4217}EUR", fact.Unit);
        Assert.Equal("{https://e/t}Italy", fact.Dimensions["{https://e/t}Axis"]);
    }

    [Fact]
    public void Last_day_is_the_day_before_an_exclusive_midnight_end()
    {
        Assert.Equal(new DateTime(2025, 1, 1), Document.Facts[0].Period!.Start);
        Assert.Equal(new DateOnly(2025, 12, 31), Document.Facts[0].Period!.LastDay);
        Assert.Null(Document.Facts[1].Period!.Start);
        Assert.Equal(new DateOnly(2025, 12, 31), Document.Facts[1].Period!.LastDay);
    }
}
