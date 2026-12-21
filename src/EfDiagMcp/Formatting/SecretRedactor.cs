using System.Text.RegularExpressions;

namespace EfDiagMcp.Formatting;

/// <summary>
/// Redacts sensitive values (passwords, keys, tokens, secrets) from diagnostic output
/// such as EF Core connection strings, stack traces, and command errors.
/// </summary>
public static partial class SecretRedactor
{
    public const string RedactedPlaceholder = "***REDACTED***";

    // Matches key=value pairs in ADO.NET / Npgsql / MySQL / SQLite / Azure connection strings.
    [GeneratedRegex(
        @"(?i)\b(Password|Pwd|User\s*Password|Secret|Client\s*Secret|ClientSecret|AccountKey|SharedAccessKey|SharedAccessSignature|Access\s*Key|AccessKey|Api\s*Key|ApiKey|Auth\s*Token|Access\s*Token|Token|Key)\s*=\s*(?:""[^""]*""|'[^']*'|[^;\r\n""']*)",
        RegexOptions.Compiled)]
    private static partial Regex ConnectionStringSecretRegex();

    // Matches JSON properties containing sensitive names.
    [GeneratedRegex(
        @"(?i)""(password|pwd|secret|clientSecret|accountKey|sharedAccessKey|accessKey|apiKey|accessToken|authToken|token|connectionString)""\s*:\s*""(?:\\.|[^""\\])*""",
        RegexOptions.Compiled)]
    private static partial Regex JsonSecretRegex();

    // Matches URI credentials like postgres://user:password@host/db.
    [GeneratedRegex(
        @"(?i)([a-z][a-z0-9+.\-]*://[^:@/\s]+):([^@/\s]+)@",
        RegexOptions.Compiled)]
    private static partial Regex UriCredentialRegex();

    // Matches Authorization: Bearer <token> headers.
    [GeneratedRegex(
        @"(?i)(Authorization\s*:\s*Bearer\s+)[^\s""'`,;]+",
        RegexOptions.Compiled)]
    private static partial Regex BearerTokenRegex();

    /// <summary>
    /// Masks known credential patterns in <paramref name="input"/>.
    /// </summary>
    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var result = ConnectionStringSecretRegex().Replace(input, match =>
        {
            var key = match.Groups[1].Value;
            return $"{key}={RedactedPlaceholder}";
        });

        result = UriCredentialRegex().Replace(result, match =>
            $"{match.Groups[1].Value}:{RedactedPlaceholder}@");

        result = BearerTokenRegex().Replace(result, match =>
            $"{match.Groups[1].Value}{RedactedPlaceholder}");

        result = JsonSecretRegex().Replace(result, match =>
        {
            var key = match.Groups[1].Value;
            // Only redact connectionString if it doesn't already look clean; safer to mask password inside it.
            if (key.Equals("connectionString", StringComparison.OrdinalIgnoreCase))
            {
                return match.Value;
            }

            return $"\"{key}\":\"{RedactedPlaceholder}\"";
        });

        return result;
    }
}
