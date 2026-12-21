# ef-diag-mcp

A lightweight, **read-only** [Model Context Protocol (MCP)](https://modelcontextprotocol.io) server for **Entity Framework Core** local diagnostics.

Stop copying and pasting walls of `dotnet ef` terminal output into your coding agent. Pair `ef-diag-mcp` with the official Angular CLI MCP server (`@angular/cli mcp`) for a clean, modern .NET + Angular agent workflow.

## Why?
- **Read-only by design:** Never runs `database update` or modifies your repo—safe to leave enabled in Claude Code, Codex, and Cursor.
- **Token-efficient output:** Strips MSBuild banners and ANSI noise, returning compact, structured JSON.
- **Secret-safe:** Automatically redacts passwords and keys from connection strings.
- **Zero-config:** Auto-detects your `.csproj` and startup project (or accepts explicit paths).

## Prerequisites
- .NET 9 SDK or newer (rolls forward to newer major versions such as .NET 10)
- `dotnet-ef` global tool (`dotnet tool install --global dotnet-ef`)

## Install
Once published to NuGet.org:
```bash
dotnet tool install --global EfDiagMcp
```

Pack and install locally from source today:
```bash
dotnet pack src/EfDiagMcp/EfDiagMcp.csproj -c Release -o ./artifacts/nupkg
dotnet tool install --global --add-source ./artifacts/nupkg EfDiagMcp
```

## Architecture

```
AI Coding Agent (Claude Code / Codex / Cursor)
        │  (stdio / JSON-RPC)
        ▼
ef-diag-mcp (Single .NET Global Tool)
  ├── MCP Tool Layer        (ModelContextProtocol C# SDK)
  ├── Project Resolver      (Finds *.csproj / --project & --startup-project)
  ├── Command Runner        (Safe ProcessStartInfo wrapper, read-only allowlist)
  └── Output Compactifier   (Strips MSBuild noise, returns crisp JSON/Markdown)
```

## Tools

All 5 tools are strictly **read-only** and validated against an allowlist in `ProcessRunner`:

| Tool Name | Underlying Command | Purpose |
| --- | --- | --- |
| `ef_dbcontext_list` | `dotnet ef dbcontext list --json` | Lists all `DbContext` types in the project |
| `ef_dbcontext_info` | `dotnet ef dbcontext info --json` | Provider, database name, data source, and redacted metadata |
| `ef_migrations_list` | `dotnet ef migrations list --json` | Lists migrations and applied/pending status (supports `--no-connect`) |
| `ef_migrations_has_pending_model_changes` | `dotnet ef migrations has-pending-model-changes` | Checks for model drift against the latest migration snapshot |
| `ef_migrations_script` | `dotnet ef migrations script` | Read-only SQL script preview (supports range, `--idempotent`, `--no-transactions`) |

Mutating commands (`database update`, `database drop`, `migrations add`, `migrations remove`, etc.) are blocked by the allowlist.

## Safety & Formatting

- **No shell interpolation:** Arguments are passed through `ProcessStartInfo.ArgumentList` with `UseShellExecute = false`.
- **Timeouts:** Default 60s timeout (clamped 5–300s) with process-tree termination.
- **Noise stripping:** `OutputCleaner` removes ANSI escape sequences, MSBuild banners, restore logs, and extra blank lines.
- **Secret redaction:** `SecretRedactor` masks connection string passwords, keys, SAS tokens, URI credentials, Bearer tokens, and sensitive JSON fields.
- **Clean stdio transport:** All host logs are routed to `stderr` so `stdout` carries only JSON-RPC frames.

## MCP Client Configuration

Example configuration for Claude Code / Cursor / MCP clients:

```json
{
  "mcpServers": {
    "ef-diag-mcp": {
      "command": "ef-diag-mcp"
    }
  }
}
```

## Development

```bash
dotnet build EfDiagMcp.sln
dotnet test EfDiagMcp.sln
dotnet pack src/EfDiagMcp/EfDiagMcp.csproj -c Release
```

## License

[MIT](LICENSE)
