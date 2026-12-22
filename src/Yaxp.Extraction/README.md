# Yaxp.Extraction

Reads financial reports in xBRL-JSON, recognizes their format and taxonomy version, and extracts the values listed in a JSON configuration. Part of yaxp (*yet another XBRL parser*).

```
dotnet add package Yaxp.Extraction
```

```csharp
using Yaxp.Core;
using Yaxp.Extraction;

var extractor = new Extractor(YaxpConfig.Load("config.json"));

using var report = File.OpenRead("report.json");
var result = extractor.Extract(report);

Console.WriteLine(result.Values["revenue"].Number);
```

Add [Yaxp.Mapping](https://www.nuget.org/packages/Yaxp.Mapping) to map the values onto your own containers.

Documentation: <https://ngwes.github.io/yaxp/>
