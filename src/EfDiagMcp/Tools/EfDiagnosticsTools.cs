using System.ComponentModel;
using System.Text.Json;
using EfDiagMcp.Execution;
using EfDiagMcp.Formatting;
using ModelContextProtocol.Server;

namespace EfDiagMcp.Tools;

/// <summary>
/// Read-only Entity Framework Core diagnostic tools exposed over MCP.
/// Every command is validated against <see cref="ProcessRunner"/>'s read-only allowlist,
/// stripped of MSBuild/ANSI noise, and redacted for secrets before returning.
/// </summary>
[McpServerToolType]
public sealed class EfDiagnosticsTools(ProjectResolver projectResolver, ProcessRunner processRunner)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [McpServerTool(Name = "ef_dbcontext_list")]
    [Description("Lists all EF Core DbContext types discovered in the project (read-only).")]
    public Task<string> ListDbContextsAsync(
        [Description("Optional path to the EF Core migrations/data .csproj file.")] string? project = null,
        [Description("Optional path to the startup .csproj file.")] string? startupProject = null,
        [Description("Optional working directory for project auto-detection.")] string? workingDirectory = null,
        [Description("Skip building the project before running dotnet ef.")] bool noBuild = false,
        [Description("Command timeout in seconds (default 60).")] int timeoutSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "dbcontext", "list", "--json", "--no-color" };
        if (noBuild)
        {
            args.Add("--no-build");
        }

        return ExecuteEfCommandAsync(
            args,
            project,
            startupProject,
            workingDirectory,
            context: null,
            expectJson: true,
            timeoutSeconds,
            cancellationToken);
    }

    [McpServerTool(Name = "ef_dbcontext_info")]
    [Description("Gets read-only diagnostic info (provider, database name, data source, redacted metadata) for an EF Core DbContext.")]
    public Task<string> GetDbContextInfoAsync(
        [Description("Optional DbContext class name when multiple contexts exist.")] string? context = null,
        [Description("Optional path to the EF Core migrations/data .csproj file.")] string? project = null,
        [Description("Optional path to the startup .csproj file.")] string? startupProject = null,
        [Description("Optional working directory for project auto-detection.")] string? workingDirectory = null,
        [Description("Skip building the project before running dotnet ef.")] bool noBuild = false,
        [Description("Command timeout in seconds (default 60).")] int timeoutSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "dbcontext", "info", "--json", "--no-color" };
        if (noBuild)
        {
            args.Add("--no-build");
        }

        return ExecuteEfCommandAsync(
            args,
            project,
            startupProject,
            workingDirectory,
            context,
            expectJson: true,
            timeoutSeconds,
            cancellationToken);
    }

    [McpServerTool(Name = "ef_migrations_list")]
    [Description("Lists EF Core migrations and whether each migration is applied or pending (read-only).")]
    public Task<string> ListMigrationsAsync(
        [Description("Optional DbContext class name when multiple contexts exist.")] string? context = null,
        [Description("Optional path to the EF Core migrations/data .csproj file.")] string? project = null,
        [Description("Optional path to the startup .csproj file.")] string? startupProject = null,
        [Description("Optional working directory for project auto-detection.")] string? workingDirectory = null,
        [Description("Skip building the project before running dotnet ef.")] bool noBuild = false,
        [Description("Do not connect to the database; list local migration files only.")] bool noConnect = false,
        [Description("Command timeout in seconds (default 60).")] int timeoutSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "migrations", "list", "--json", "--no-color" };
        if (noBuild)
        {
            args.Add("--no-build");
        }

        if (noConnect)
        {
            args.Add("--no-connect");
        }

        return ExecuteEfCommandAsync(
            args,
            project,
            startupProject,
            workingDirectory,
            context,
            expectJson: true,
            timeoutSeconds,
            cancellationToken);
    }

    [McpServerTool(Name = "ef_migrations_has_pending_model_changes")]
    [Description("Checks whether the EF Core model has pending changes not yet captured in a migration (read-only).")]
    public Task<string> HasPendingModelChangesAsync(
        [Description("Optional DbContext class name when multiple contexts exist.")] string? context = null,
        [Description("Optional path to the EF Core migrations/data .csproj file.")] string? project = null,
        [Description("Optional path to the startup .csproj file.")] string? startupProject = null,
        [Description("Optional working directory for project auto-detection.")] string? workingDirectory = null,
        [Description("Skip building the project before running dotnet ef.")] bool noBuild = false,
        [Description("Command timeout in seconds (default 60).")] int timeoutSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "migrations", "has-pending-model-changes", "--no-color" };
        if (noBuild)
        {
            args.Add("--no-build");
        }

        return ExecuteEfCommandAsync(
            args,
            project,
            startupProject,
            workingDirectory,
            context,
            expectJson: false,
            timeoutSeconds,
            cancellationToken);
    }

    [McpServerTool(Name = "ef_migrations_script")]
    [Description("Generates a read-only SQL migration script preview without executing anything against a database.")]
    public Task<string> ScriptMigrationsAsync(
        [Description("Optional starting migration name (defaults to '0' for initial database).")] string? fromMigration = null,
        [Description("Optional ending migration name (defaults to latest).")] string? toMigration = null,
        [Description("Generate an idempotent SQL script guarded by migration history checks.")] bool idempotent = false,
        [Description("Omit transaction statements from the generated SQL script.")] bool noTransactions = false,
        [Description("Optional DbContext class name when multiple contexts exist.")] string? context = null,
        [Description("Optional path to the EF Core migrations/data .csproj file.")] string? project = null,
        [Description("Optional path to the startup .csproj file.")] string? startupProject = null,
        [Description("Optional working directory for project auto-detection.")] string? workingDirectory = null,
        [Description("Skip building the project before running dotnet ef.")] bool noBuild = false,
        [Description("Command timeout in seconds (default 60).")] int timeoutSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "migrations", "script" };

        if (!string.IsNullOrWhiteSpace(fromMigration))
        {
            args.Add(fromMigration);
            if (!string.IsNullOrWhiteSpace(toMigration))
            {
                args.Add(toMigration);
            }
        }
        else if (!string.IsNullOrWhiteSpace(toMigration))
        {
            args.Add("0");
            args.Add(toMigration);
        }

        if (idempotent)
        {
            args.Add("--idempotent");
        }

        if (noTransactions)
        {
            args.Add("--no-transactions");
        }

        if (noBuild)
        {
            args.Add("--no-build");
        }

        args.Add("--no-color");

        return ExecuteEfCommandAsync(
            args,
            project,
            startupProject,
            workingDirectory,
            context,
            expectJson: false,
            timeoutSeconds,
            cancellationToken);
    }

    private async Task<string> ExecuteEfCommandAsync(
        List<string> args,
        string? project,
        string? startupProject,
        string? workingDirectory,
        string? context,
        bool expectJson,
        int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        try
        {
            var resolved = projectResolver.Resolve(workingDirectory, project, startupProject);

            if (!string.IsNullOrWhiteSpace(resolved.ProjectPath))
            {
                args.Add("--project");
                args.Add(resolved.ProjectPath);
            }

            if (!string.IsNullOrWhiteSpace(resolved.StartupProjectPath))
            {
                args.Add("--startup-project");
                args.Add(resolved.StartupProjectPath);
            }

            if (!string.IsNullOrWhiteSpace(context))
            {
                args.Add("--context");
                args.Add(context);
            }

            var timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 300));
            var result = await processRunner
                .RunDotnetEfAsync(args, resolved.WorkingDirectory, timeout, cancellationToken)
                .ConfigureAwait(false);

            var cleanStdOut = OutputCleaner.Clean(result.StdOut);
            var cleanStdErr = OutputCleaner.Clean(result.StdErr);

            object? parsedData = null;
            if (expectJson && result.ExitCode == 0)
            {
                var jsonPayload = OutputCleaner.ExtractJsonPayload(result.StdOut);
                if (jsonPayload is not null)
                {
                    try
                    {
                        parsedData = JsonSerializer.Deserialize<JsonElement>(jsonPayload);
                    }
                    catch (JsonException)
                    {
                        parsedData = null;
                    }
                }
            }

            var response = new
            {
                ok = result.ExitCode == 0 && !result.TimedOut,
                command = $"dotnet ef {string.Join(' ', args.Take(2))}",
                exitCode = result.ExitCode,
                timedOut = result.TimedOut,
                durationMs = (long)result.Duration.TotalMilliseconds,
                project = resolved.ProjectPath,
                startupProject = resolved.StartupProjectPath,
                data = parsedData,
                output = parsedData is null ? cleanStdOut : null,
                error = string.IsNullOrEmpty(cleanStdErr) ? null : cleanStdErr
            };

            return JsonSerializer.Serialize(response, JsonOptions);
        }
        catch (Exception ex)
        {
            var errorResponse = new
            {
                ok = false,
                command = $"dotnet ef {string.Join(' ', args.Take(2))}",
                error = SecretRedactor.Redact(ex.Message)
            };

            return JsonSerializer.Serialize(errorResponse, JsonOptions);
        }
    }
}
