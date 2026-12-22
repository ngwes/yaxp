# yaxp

**yaxp** stands for *yet another XBRL parser*. It is a .NET library that reads financial reports in [xBRL-JSON](https://www.xbrl.org/guidance/xbrl-json-tutorial/), picks out the values you care about, and maps them onto containers you define. Everything is driven by a single JSON configuration file.

<!-- docs-site:skip-start -->
Documentation site: <https://ngwes.github.io/yaxp/>
<!-- docs-site:skip-end -->

## How it works

```
xBRL-JSON --> Extraction --> alias: value --> Mapping --> your containers
                  ^                              ^
                  +--------- config.json --------+
```

1. **Recognize the version.** The document's format and taxonomy are compared with the *profiles* in the configuration. Exactly one must match.
2. **Extract.** The matching profile says which facts to read, and gives each one an alias such as `revenue`.
3. **Map.** Each field of your containers is an alias (copied as is) or an algebraic expression over aliases.

Only extraction depends on the version. To support a new taxonomy, add a profile that uses the same aliases; the mapping stays the same.

| Project | Purpose | NuGet package |
|---|---|---|
| `Yaxp.Core` | Configuration and shared types | [Yaxp.Core](https://www.nuget.org/packages/Yaxp.Core) |
| `Yaxp.Extraction` | Version recognition and value extraction | [Yaxp.Extraction](https://www.nuget.org/packages/Yaxp.Extraction) |
| `Yaxp.Mapping` | 1:1 copies and algebra into containers | [Yaxp.Mapping](https://www.nuget.org/packages/Yaxp.Mapping) |
| `Yaxp.Mcp` | Optional MCP server, for AI assistants | [Yaxp.Mcp](https://www.nuget.org/packages/Yaxp.Mcp), a .NET tool |
| `Yaxp.Service` | Optional HTTP API over the two modules | no |

Extraction and Mapping do not depend on each other, so you can use either one alone.

## Install

The libraries target .NET 10:

```
dotnet add package Yaxp.Extraction
dotnet add package Yaxp.Mapping
```

`Yaxp.Core` comes with either of them. To use yaxp from an AI assistant instead, see [MCP server](#mcp-server). The HTTP service is not packaged: run it from a clone of the repository with `dotnet run --project src/Yaxp.Service`.

## Example

A minimal report, with two years of revenue and one year of costs:

<!-- example:report -->
```json
{
  "documentInfo": {
    "documentType": "https://xbrl.org/2021/xbrl-json",
    "namespaces": {
      "tax": "https://example.com/tax/2025",
      "iso4217": "http://www.xbrl.org/2003/iso4217"
    },
    "taxonomy": ["https://example.com/tax/2025/entry.xsd"]
  },
  "facts": {
    "f1": {
      "value": "1000", "decimals": 0,
      "dimensions": { "concept": "tax:Revenue", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00", "unit": "iso4217:EUR" }
    },
    "f2": {
      "value": "800", "decimals": 0,
      "dimensions": { "concept": "tax:Revenue", "period": "2024-01-01T00:00:00/2025-01-01T00:00:00", "unit": "iso4217:EUR" }
    },
    "f3": {
      "value": "600", "decimals": 0,
      "dimensions": { "concept": "tax:Costs", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00", "unit": "iso4217:EUR" }
    },
    "f4": {
      "value": "250", "decimals": 0,
      "dimensions": { "concept": "tax:Revenue", "period": "2025-01-01T00:00:00/2026-01-01T00:00:00", "unit": "iso4217:EUR", "tax:RegionAxis": "tax:Italy" }
    }
  }
}
```

The configuration:

<!-- example:config -->
```json
{
  "profiles": [
    {
      "id": "example-2025",
      "match": {
        "documentType": "https://xbrl.org/2021/xbrl-json",
        "namespaces": ["https://example.com/tax/2025"]
      },
      "namespaces": { "t": "https://example.com/tax/2025" },
      "extract": {
        "revenue": { "concept": "t:Revenue", "type": "number", "unit": "iso4217:EUR", "required": true },
        "previousRevenue": { "concept": "t:Revenue", "type": "number", "period": "previous" },
        "costs": { "concept": "t:Costs", "type": "number" },
        "revenueItaly": { "concept": "t:Revenue", "type": "number", "dimensions": { "t:RegionAxis": "t:Italy" } }
      }
    }
  ],
  "mapping": {
    "IncomeStatement": {
      "revenue": "revenue",
      "margin": "revenue - costs",
      "marginPercent": "(revenue - costs) / revenue * 100",
      "growth": "revenue - previousRevenue"
    },
    "Regions": {
      "italyShare": "revenueItaly / revenue"
    }
  }
}
```

### As a library

```csharp
using Yaxp.Core;
using Yaxp.Extraction;
using Yaxp.Mapping;

var config = YaxpConfig.Load("config.json");
var extractor = new Extractor(config); // both are reusable and thread-safe
var mapper = new Mapper(config);

using var report = File.OpenRead("report.json");
var extraction = extractor.Extract(report);
var result = mapper.Map(extraction.Values);

Console.WriteLine(result.Containers["IncomeStatement"]["margin"]); // 400
```

To look inside a report without a configuration, use `XbrlDocument.Parse(stream)`: it exposes the document's version, namespaces and facts, read-only.

### As a service

`POST /process` takes the report as the request body. An optional `date` query parameter sets the closing date, for example `/process?date=2025-12-31`.

<!-- example:response -->
```json
{
  "profileId": "example-2025",
  "reportDate": "2025-12-31",
  "containers": {
    "IncomeStatement": { "revenue": 1000, "margin": 400, "marginPercent": 40.0, "growth": 200 },
    "Regions": { "italyShare": 0.25 }
  },
  "errors": []
}
```

| Status | Meaning |
|---|---|
| 200 | Processed. Fields that could not be calculated are `null` and listed in `errors` |
| 400 | The body is not valid xBRL-JSON |
| 422 | Unknown version, conflicting values, or a required value is missing |

The service reads `yaxp-config.json` from its own folder. Set `Yaxp:ConfigPath` (environment variable `Yaxp__ConfigPath`) to use another file. The [bundled configuration](https://github.com/ngwes/yaxp/blob/main/src/Yaxp.Service/yaxp-config.json) reads IFRS 2024 reports from listed EU companies.

## MCP server

[`Yaxp.Mcp`](https://www.nuget.org/packages/Yaxp.Mcp) lets an AI assistant explore a report, write a configuration for it and try it out. It runs locally over stdio, only reads files, and refuses URLs and `\\server\share` paths.

It needs the [.NET 10 SDK](https://dotnet.microsoft.com/download), and nothing else to install: `dotnet dnx` downloads the package the first time and runs it. In Claude Code:

```
claude mcp add yaxp -- dotnet dnx Yaxp.Mcp --yes
```

In other clients, add it to the MCP configuration. The file and the name of the outer property depend on the client; VS Code, for example, uses `servers` in `.vscode/mcp.json`.

```json
{
  "mcpServers": {
    "yaxp": {
      "command": "dotnet",
      "args": ["dnx", "Yaxp.Mcp", "--yes"]
    }
  }
}
```

To stay on one version, write it after the name: `Yaxp.Mcp@0.1.0`.

| Tool | What it does |
|---|---|
| `describe_report` | Format and taxonomy version, namespaces, number of facts, periods covered |
| `find_facts` | Searches facts by concept, period or dimension. Returns 20 by default, 200 at most |
| `check_config` | Validates a configuration and explains the errors |
| `process_report` | Applies a configuration to a report and returns the containers |

Then ask in plain words, giving file paths:

> Look at `C:\reports\acme-2025.json` and write a yaxp configuration that extracts revenue, operating costs and total assets, for this year and the previous one. Check it, then run it on the report.

The server can read any file your user account can, so approve its calls accordingly.

## Configuration reference

### `match`

| Property | Meaning |
|---|---|
| `documentType` | Required. Must equal the document's `documentType` |
| `namespaces` | Namespace URIs the document must declare |
| `taxonomy` | A URL that must appear in the document's `taxonomy` list |

At least one of `namespaces` and `taxonomy` is required. For ESEF reports use `namespaces`: the taxonomy URL can differ for every company.

### `extract`

| Property | Meaning |
|---|---|
| `concept` | Required. The concept to read, using the profile's own prefixes |
| `type` | Required. `number` or `text` |
| `period` | `current` (default) or `previous` |
| `unit` | Only accept this unit, e.g. `iso4217:EUR` or `iso4217:EUR/xbrli:shares` |
| `dimensions` | Read a breakdown instead of the total. Must match the fact's dimensions exactly |
| `required` | Fail if the value is missing. Default `false` |

### `mapping`

Expressions support `+ - * /`, parentheses, negative numbers, numeric constants and aliases. Text values can only be copied 1:1.

## Behavior worth knowing

- **Prefixes don't matter.** Names are compared by full namespace, whatever prefixes the document uses.
- **Numbers are `decimal`**, never floating point.
- **Missing is not zero.** A missing optional value is `null`, and so is any expression that uses it.
- **Conflicts are errors.** If several facts match with different values, extraction fails rather than choosing one.
- **The closing date** defaults to the latest period end among the configured concepts. It is always returned as `reportDate`.
- **Configuration errors surface early**: bad syntax, unknown aliases and undeclared prefixes fail at startup.

## Limitations

- Input must be xBRL-JSON. XBRL XML and iXBRL need converting first, for example with [Arelle](https://arelle.org).
- Only year-long periods (350 to 380 days) and point-in-time values are read. Quarters and short first years are ignored.
- `previous` looks for the same closing date one year earlier, so it misses 52/53-week fiscal years.
- Reports are not validated against their taxonomy.

## Contributing

See [CONTRIBUTING.md](https://github.com/ngwes/yaxp/blob/main/CONTRIBUTING.md): how to report a problem, propose a change and open a pull request.

## License

yaxp is licensed under the [MIT License](https://github.com/ngwes/yaxp/blob/main/LICENSE). Copyright (c) 2026 ngwes.

The sample reports in `tests/fixtures` are public company filings, not part of yaxp: the license does not cover them.
