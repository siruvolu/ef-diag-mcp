using EfDiagMcp.Execution;

namespace EfDiagMcp.Tests;

public sealed class ProcessRunnerTests
{
    [Theory]
    [InlineData("dbcontext", "list")]
    [InlineData("dbcontext", "info")]
    [InlineData("dbcontext", "script")]
    [InlineData("migrations", "list")]
    [InlineData("migrations", "script")]
    [InlineData("migrations", "has-pending-model-changes")]
    public void EnsureReadOnlyAllowed_AllowsDiagnosticCommands(string area, string command)
    {
        var exception = Record.Exception(() => ProcessRunner.EnsureReadOnlyAllowed([area, command, "--no-color"]));

        Assert.Null(exception);
    }

    [Fact]
    public void EnsureReadOnlyAllowed_AllowsVersionFlag()
    {
        var exception = Record.Exception(() => ProcessRunner.EnsureReadOnlyAllowed(["--version"]));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("database", "update")]
    [InlineData("database", "drop")]
    [InlineData("migrations", "add")]
    [InlineData("migrations", "remove")]
    [InlineData("migrations", "bundle")]
    [InlineData("dbcontext", "scaffold")]
    [InlineData("dbcontext", "optimize")]
    public void EnsureReadOnlyAllowed_BlocksMutatingCommands(string area, string command)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => ProcessRunner.EnsureReadOnlyAllowed([area, command]));

        Assert.Contains("blocked by the read-only allowlist", ex.Message);
    }

    [Fact]
    public void EnsureReadOnlyAllowed_BlocksEmptyOrSingleUnknownArg()
    {
        Assert.Throws<InvalidOperationException>(() => ProcessRunner.EnsureReadOnlyAllowed([]));
        Assert.Throws<InvalidOperationException>(() => ProcessRunner.EnsureReadOnlyAllowed(["database"]));
    }
}
