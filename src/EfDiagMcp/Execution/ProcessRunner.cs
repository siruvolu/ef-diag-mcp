using System.Diagnostics;
using System.Text;

namespace EfDiagMcp.Execution;

/// <summary>
/// Result of executing an allowlisted <c>dotnet ef</c> command.
/// </summary>
public sealed record ProcessResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    bool TimedOut,
    TimeSpan Duration);

/// <summary>
/// Executes <c>dotnet ef</c> commands safely using <see cref="ProcessStartInfo.ArgumentList"/>
/// with a strict read-only command allowlist and configurable execution timeout.
/// </summary>
public sealed class ProcessRunner
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "dbcontext list",
        "dbcontext info",
        "dbcontext script",
        "migrations list",
        "migrations script",
        "migrations has-pending-model-changes",
        "--version"
    };

    /// <summary>
    /// Validates that the EF Core subcommand is on the read-only allowlist.
    /// Throws <see cref="InvalidOperationException"/> for any mutating or unknown command.
    /// </summary>
    public static void EnsureReadOnlyAllowed(IReadOnlyList<string> efArgs)
    {
        if (efArgs.Count == 0)
        {
            throw new InvalidOperationException("No dotnet-ef command arguments were provided.");
        }

        if (efArgs[0].Equals("--version", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (efArgs.Count < 2)
        {
            throw new InvalidOperationException(
                $"Command 'dotnet ef {efArgs[0]}' is not on the read-only allowlist.");
        }

        var key = $"{efArgs[0]} {efArgs[1]}";
        if (!AllowedCommands.Contains(key))
        {
            throw new InvalidOperationException(
                $"Command 'dotnet ef {key}' is blocked by the read-only allowlist. " +
                $"Allowed commands: {string.Join(", ", AllowedCommands.Order())}.");
        }
    }

    /// <summary>
    /// Runs <c>dotnet ef</c> with the provided arguments and timeout.
    /// Arguments are passed directly via <see cref="ProcessStartInfo.ArgumentList"/> without shell interpolation.
    /// </summary>
    public async Task<ProcessResult> RunDotnetEfAsync(
        IReadOnlyList<string> efArgs,
        string workingDirectory,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        EnsureReadOnlyAllowed(efArgs);

        var effectiveTimeout = timeout ?? DefaultTimeout;
        var stopwatch = Stopwatch.StartNew();

        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        startInfo.ArgumentList.Add("ef");
        foreach (var arg in efArgs)
        {
            startInfo.ArgumentList.Add(arg);
        }

        // Encourage clean non-colorized output from dotnet CLI tools.
        startInfo.Environment["NO_COLOR"] = "1";
        startInfo.Environment["DOTNET_NOLOGO"] = "1";
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        using var process = new Process { StartInfo = startInfo };
        var stdOutBuilder = new StringBuilder();
        var stdErrBuilder = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdOutBuilder.AppendLine(e.Data);
            }
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdErrBuilder.AppendLine(e.Data);
            }
        };

        if (!process.Start())
        {
            throw new InvalidOperationException("Failed to start 'dotnet ef' process.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(effectiveTimeout);

        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            // Flush asynchronous stdout/stderr event handlers.
            process.WaitForExit();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            timedOut = true;
            TryKillProcessTree(process);
        }

        stopwatch.Stop();

        return new ProcessResult(
            ExitCode: timedOut ? -1 : process.ExitCode,
            StdOut: stdOutBuilder.ToString(),
            StdErr: stdErrBuilder.ToString(),
            TimedOut: timedOut,
            Duration: stopwatch.Elapsed);
    }

    private static void TryKillProcessTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // Process already exited between check and kill.
        }
    }
}
