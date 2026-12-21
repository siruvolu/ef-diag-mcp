using EfDiagMcp.Formatting;

namespace EfDiagMcp.Tests;

public sealed class OutputCleanerTests
{
    [Fact]
    public void Clean_StripsAnsiEscapeCodesAndMsBuildNoise()
    {
        const string raw =
            "\u001b[32mBuild started...\u001b[0m\r\n" +
            "Determining projects to restore...\r\n" +
            "  All projects are up-to-date for restore.\r\n" +
            "  MyApp.Data -> /repo/src/MyApp.Data/bin/Debug/net9.0/MyApp.Data.dll\r\n" +
            "\u001b[32mBuild succeeded.\u001b[0m\r\n" +
            "    0 Warning(s)\r\n" +
            "    0 Error(s)\r\n" +
            "Time Elapsed 00:00:02.15\r\n" +
            "\r\n\r\n" +
            "20250101000000_InitialCreate\r\n" +
            "20250102000000_AddOrders (Pending)\r\n";

        var cleaned = OutputCleaner.Clean(raw);

        Assert.DoesNotContain("\u001b[", cleaned);
        Assert.DoesNotContain("Build started...", cleaned);
        Assert.DoesNotContain("Build succeeded.", cleaned);
        Assert.DoesNotContain("Determining projects to restore", cleaned);
        Assert.DoesNotContain("All projects are up-to-date", cleaned);
        Assert.DoesNotContain("MyApp.Data.dll", cleaned);
        Assert.DoesNotContain("Time Elapsed", cleaned);
        Assert.DoesNotContain("0 Warning(s)", cleaned);
        Assert.Equal("20250101000000_InitialCreate\n20250102000000_AddOrders (Pending)", cleaned);
    }

    [Fact]
    public void Clean_CollapsesExcessiveBlankLines()
    {
        const string raw = "Line 1\n\n\n\n\nLine 2\n";

        var cleaned = OutputCleaner.Clean(raw);

        Assert.Equal("Line 1\n\nLine 2", cleaned);
    }

    [Fact]
    public void Clean_RedactsSecretsByDefault()
    {
        const string raw =
            "Build started...\n" +
            "Server=db.internal;Database=app;User Id=sa;Password=SuperSecret123!;\n";

        var cleaned = OutputCleaner.Clean(raw);

        Assert.DoesNotContain("SuperSecret123!", cleaned);
        Assert.Contains($"Password={SecretRedactor.RedactedPlaceholder}", cleaned);
    }

    [Fact]
    public void ExtractJsonPayload_ExtractsArrayFromNoisyOutput()
    {
        const string raw =
            "Build started...\n" +
            "Build succeeded.\n" +
            "[\n  { \"id\": \"20250101_Init\", \"applied\": true }\n]\n";

        var json = OutputCleaner.ExtractJsonPayload(raw);

        Assert.NotNull(json);
        Assert.StartsWith("[", json);
        Assert.EndsWith("]", json);
        Assert.Contains("\"id\": \"20250101_Init\"", json);
    }

    [Fact]
    public void ExtractJsonPayload_ReturnsNullWhenNoJsonPresent()
    {
        var json = OutputCleaner.ExtractJsonPayload("Build started...\nBuild succeeded.\nNo migrations were found.");

        Assert.Null(json);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Clean_HandlesNullOrEmpty(string? input)
    {
        Assert.Equal(string.Empty, OutputCleaner.Clean(input));
    }
}
