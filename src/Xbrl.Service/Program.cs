using Xbrl.Core;
using Xbrl.Extraction;
using Xbrl.Mapping;

var builder = WebApplication.CreateBuilder(args);

// An invalid configuration must prevent startup, not make requests fail.
var configPath = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Xbrl:ConfigPath"] ?? "xbrl-config.json");
var config = XbrlConfig.Load(configPath);
var extractor = new Extractor(config);
var mapper = new Mapper(config);

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/process", async (HttpRequest request, DateOnly? date, CancellationToken cancellation) =>
{
    using var body = new MemoryStream();
    await request.Body.CopyToAsync(body, cancellation);
    body.Position = 0;

    try
    {
        var extraction = extractor.Extract(body, date);
        var mapping = mapper.Map(extraction.Values);
        return Results.Ok(new { extraction.ProfileId, extraction.ReportDate, mapping.Containers, mapping.Errors });
    }
    catch (XbrlFormatException e)
    {
        return Results.BadRequest(new { errors = new[] { e.Message } });
    }
    catch (ExtractionException e)
    {
        return Results.UnprocessableEntity(new { errors = e.Errors });
    }
});

app.Run();
