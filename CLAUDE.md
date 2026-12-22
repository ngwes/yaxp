# yaxp

.NET 10 library that extracts values from xBRL-JSON and maps them onto containers, driven by one JSON config. See `README.md` for behavior and `docs/design.md` for design decisions.

## Commands

- Build: `dotnet build` (warnings are errors)
- Test: `dotnet test`; one project: `dotnet test tests/Yaxp.Mapping.Tests`
- Run the API: `dotnet run --project src/Yaxp.Service`
- Packages: `dotnet pack -o artifacts`
- CI (`.github/workflows/ci.yml`) builds, tests and packs every push and pull request to `main`.
- Release: `.github/workflows/publish.yml`, started by hand; its header explains how. Versions on nuget.org cannot be replaced or deleted.
- Documentation site: `site/`, generated from `README.md` (see `site/README.md`). In `site/`: `npm ci`, `npm run build`. Links in the README must be `#anchors` or absolute URLs.

## Architecture

- `Yaxp.Core`, `Yaxp.Extraction` and `Yaxp.Mapping` are packaged as NuGet libraries; treat their public types as API.
- Extraction and Mapping must not reference each other. They share only Core types.
- `Yaxp.Service` (HTTP) and `Yaxp.Mcp` (MCP over stdio, packaged as a .NET tool) are thin optional hosts. No business logic there, and the libraries must not depend on them.
- `Yaxp.Mcp` only reads local files. stdout belongs to the protocol: log to stderr. Errors meant for the client must be `McpException`. Keep the versions in `.mcp/server.json` equal to `Directory.Build.props`.

## Rules

- Compare names by expanded namespace (`{uri}name`), never by prefix.
- Numbers are `decimal`. Missing values are `null`, never zero.
- Never pick silently between conflicting facts: report an error.
- Period ends are exclusive in xBRL-JSON: 31/12/2025 is `2026-01-01T00:00:00`.
- Validate configuration in constructors, so mistakes surface at startup.
- Write everything in the repository in English: code, comments, error messages, tests, docs and commit messages.
- Write a failing test first. `tests/fixtures` holds trimmed real filings: do not edit their values.
