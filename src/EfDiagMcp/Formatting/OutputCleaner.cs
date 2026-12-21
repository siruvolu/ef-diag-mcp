using System.Text.RegularExpressions;

namespace EfDiagMcp.Formatting;

/// <summary>
/// Strips ANSI color codes, MSBuild build banners, and noisy scaffolding output
/// from <c>dotnet ef</c> command output so AI coding agents receive compact text.
/// </summary>
public static partial class OutputCleaner
{
    // Matches ANSI escape sequences (colors, cursor movement, OSC sequences).
    [GeneratedRegex(@"\x1B(?:\[[0-9;?]*[ -/]*[@-~]|\][^\x07]*\x07)", RegexOptions.Compiled)]
    private static partial Regex AnsiEscapeRegex();

    // Collapses 3+ consecutive newlines down to 2.
    [GeneratedRegex(@"\n{3,}", RegexOptions.Compiled)]
    private static partial Regex ExcessiveNewlinesRegex();

    // Noise lines emitted by dotnet build / MSBuild / NuGet restore before dotnet ef output.
    private static readonly Regex[] NoiseLinePatterns =
    [
        new(@"^\s*Build started\.\.\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Build succeeded\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Build FAILED\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Determining projects to restore\.\.\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*All projects are up-to-date for restore\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Restored\s+.+\(in\s+[^)]+\)\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Restore complete\b.*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*MSBuild version\b.*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Time Elapsed\s+\d+:\d+:\d+\.\d+\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*\d+\s+Warning\(s\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*\d+\s+Error\(s\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*.+\s+->\s+.+\.(?:dll|exe)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^\s*Copyright \(C\) Microsoft Corporation\..*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    ];

    /// <summary>
    /// Cleans raw stdout/stderr text by stripping ANSI codes, removing MSBuild noise lines,
    /// normalizing line endings, collapsing extra blank lines, and redacting secrets.
    /// </summary>
    public static string Clean(string? rawOutput, bool redactSecrets = true)
    {
        if (string.IsNullOrEmpty(rawOutput))
        {
            return string.Empty;
        }

        // Strip ANSI escape codes and normalize line endings.
        var normalized = AnsiEscapeRegex()
            .Replace(rawOutput, string.Empty)
            .Replace("\r\n", "\n")
            .Replace('\r', '\n');

        var keptLines = new List<string>();
        foreach (var rawLine in normalized.Split('\n'))
        {
            if (IsNoiseLine(rawLine))
            {
                continue;
            }

            keptLines.Add(rawLine.TrimEnd());
        }

        var cleaned = string.Join('\n', keptLines);
        cleaned = ExcessiveNewlinesRegex().Replace(cleaned, "\n\n").Trim();

        return redactSecrets ? SecretRedactor.Redact(cleaned) : cleaned;
    }

    /// <summary>
    /// Extracts the JSON array or object payload when <c>dotnet ef --json</c> wraps output
    /// with extra banner lines. Returns <c>null</c> if no JSON payload is detected.
    /// </summary>
    public static string? ExtractJsonPayload(string? rawOutput)
    {
        var cleaned = Clean(rawOutput, redactSecrets: true);
        if (string.IsNullOrEmpty(cleaned))
        {
            return null;
        }

        var firstObj = cleaned.IndexOf('{');
        var firstArr = cleaned.IndexOf('[');

        var start = (firstObj, firstArr) switch
        {
            (-1, -1) => -1,
            (-1, var a) => a,
            (var o, -1) => o,
            (var o, var a) => Math.Min(o, a)
        };

        if (start < 0)
        {
            return null;
        }

        var closingChar = cleaned[start] == '{' ? '}' : ']';
        var end = cleaned.LastIndexOf(closingChar);
        if (end <= start)
        {
            return null;
        }

        return cleaned[start..(end + 1)].Trim();
    }

    private static bool IsNoiseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        foreach (var pattern in NoiseLinePatterns)
        {
            if (pattern.IsMatch(line))
            {
                return true;
            }
        }

        return false;
    }
}
