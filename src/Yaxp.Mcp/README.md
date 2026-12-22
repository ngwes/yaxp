# Yaxp.Mcp

MCP server that lets AI assistants explore financial reports in xBRL-JSON, and write and try out yaxp (*yet another XBRL parser*) configurations. It runs locally over stdio and only reads files.

It needs the .NET 10 SDK. Add it to your MCP client:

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

| Tool | What it does |
|---|---|
| `describe_report` | Format and taxonomy version, namespaces, number of facts, periods covered |
| `find_facts` | Searches facts by concept, period or dimension |
| `check_config` | Validates a configuration and explains the errors |
| `process_report` | Applies a configuration to a report and returns the containers |

The server can read any file your user account can, so approve its calls accordingly.

Documentation: <https://ngwes.github.io/yaxp/>
