# Yaxp.Mapping

Maps extracted values onto containers defined in a JSON configuration, 1:1 or with algebraic expressions such as `(revenue - costs) / revenue * 100`. Part of yaxp (*yet another XBRL parser*).

```
dotnet add package Yaxp.Mapping
```

```csharp
using Yaxp.Core;
using Yaxp.Mapping;

var mapper = new Mapper(YaxpConfig.Load("config.json"));
var result = mapper.Map(values); // alias -> ExtractedValue, for example from Yaxp.Extraction

Console.WriteLine(result.Containers["IncomeStatement"]["margin"]);
```

The values usually come from [Yaxp.Extraction](https://www.nuget.org/packages/Yaxp.Extraction).

Documentation: <https://ngwes.github.io/yaxp/>
