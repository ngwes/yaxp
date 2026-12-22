# Design: extraction and mapping from xBRL-JSON

Status: **approved and implemented**. The configuration format is described in the [README](../README.md#configuration-reference).

## Goal

Given an xBRL-JSON file and a configuration file, the service:

1. recognizes the document's version;
2. extracts the configured values (**Extraction** module);
3. maps them onto user-defined containers, 1:1 or with algebraic expressions (**Mapping** module).

Out of scope for now: conversion from XBRL XML/iXBRL, validation against the taxonomy, a database, a user interface.

## Structure

| Project | Responsibility | Depends on |
|---|---|---|
| `Yaxp.Core` | Configuration model, extracted values, configuration errors | - |
| `Yaxp.Extraction` | JSON reading, version recognition, fact selection | Core |
| `Yaxp.Mapping` | Expressions and filling of containers | Core |
| `Yaxp.Service` | Optional HTTP API that connects the two modules | libraries |
| `Yaxp.Mcp` | Optional MCP server that exposes reports and configurations to AI assistants | libraries |

Core, Extraction and Mapping are NuGet packages; Core comes in as a dependency of the other two. The MCP server is packaged as a .NET tool of type `McpServer`. The service is not packaged.

Extraction and Mapping do not know each other: they communicate through an `alias -> extracted value` dictionary defined in Core.

Profiles depend on the version, the mapping does not. Supporting a new taxonomy means adding a profile with the same aliases.

## Rules

**Version recognition**
- "Version" means two things: format (`documentInfo.documentType`) and taxonomy (`documentInfo.taxonomy` or the declared namespaces). A profile must match both.
- In the ESEF filings examined, the `taxonomy` URL is different for every company: the IFRS version is recognized from the namespace. `match` accepts `namespaces`, `taxonomy` or both.
- If no profile matches, or more than one does, it is an error. When none matches, the error reports the values found in the document.

**Extraction**
- Names are compared by full namespace, never by prefix.
- Without `dimensions`, only facts with no additional dimensions are taken (normally the totals). With `dimensions`, the match is exact.
- `current` is the period ending on the closing date; `previous` is the one ending a year earlier. The date can be passed in the request; otherwise it is the latest end among the facts of the configured concepts (or, if there are none, of the whole document). The response reports it.
- Period ends are midnight of the following day: 31 December 2025 is `2026-01-01T00:00:00` in the JSON.
- Durations must be between 350 and 380 days, so a year is not confused with a quarter. The tolerance is needed: OVS reports fiscal years of 366 and 367 days.
- Known limit: `previous` looks for the same date a year earlier, so it does not find fiscal years that close on a variable day (52/53 weeks).
- Several candidate facts with different values are a conflict error, never a silent choice.
- Numbers are strings in the JSON and become `decimal`.

**Mapping**
- An alias on its own is a 1:1 copy of any type.
- Expressions: `+ - * /`, unary minus, parentheses, numeric constants. Numbers only.
- If an optional value is missing, the result is `null`, not zero.
- Division by zero or text in an expression is an error that names the container and field.
- Syntax and aliases are checked against every profile when the `Mapper` is created.

**MCP server**
- Local, over stdio. Tools take file paths, because a report can be larger than a model's context.
- Read-only. Network paths are refused: on Windows, opening `\\host\share` would send the user's credentials to the host.
- Output is bounded: at most 200 facts and 20 periods, and values are cut at 300 characters. The full counts are always returned.
- Names are shown with the report's own prefixes, periods with their last day included, so they can be copied into a configuration.
- Errors in a configuration are the *result* of `check_config`, but a failure of `process_report`.

## Approaches considered

- **Expressions:** own parser (chosen) or NCalc. The grammar is small, and an own parser guarantees `decimal` and precise errors. If many functions are needed, NCalc becomes the better choice.
- **Containers:** defined in configuration (chosen) or C# classes. In configuration they can change without recompiling; an adapter to C# classes can be added later.
- **Reading the JSON:** `System.Text.Json` (chosen) or Arelle. The input is already xBRL-JSON, so Arelle would only add a Python dependency.

## Tests

The MCP tests start the real server and call it through an MCP client over stdio.

Tests use real ESEF filings from TIM and OVS, taken from filings.xbrl.org (see `tests/fixtures`).
