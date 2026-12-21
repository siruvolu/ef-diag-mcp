using EfDiagMcp.Execution;

namespace EfDiagMcp.Tests;

public sealed class ProjectResolverTests : IDisposable
{
    private readonly string _tempRoot;

    public ProjectResolverTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ef-diag-mcp-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Resolve_DetectsDataAndStartupProjects_AndIgnoresTestsAndBin()
    {
        var dataProj = CreateFile("src/MyApp.Infrastructure/MyApp.Infrastructure.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Microsoft.EntityFrameworkCore" Version="9.0.0" />
              </ItemGroup>
            </Project>
            """);
        Directory.CreateDirectory(Path.Combine(_tempRoot, "src/MyApp.Infrastructure/Migrations"));

        var apiProj = CreateFile("src/MyApp.Api/MyApp.Api.csproj", """
            <Project Sdk="Microsoft.NET.Sdk.Web">
              <ItemGroup>
                <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="9.0.0" />
              </ItemGroup>
            </Project>
            """);

        CreateFile("tests/MyApp.Tests/MyApp.Tests.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <IsTestProject>true</IsTestProject>
              </PropertyGroup>
            </Project>
            """);

        CreateFile("src/MyApp.Api/bin/Debug/net9.0/Ignored.csproj", "<Project />");

        var resolver = new ProjectResolver();
        var resolved = resolver.Resolve(_tempRoot);

        Assert.Equal(Path.GetFullPath(dataProj), resolved.ProjectPath);
        Assert.Equal(Path.GetFullPath(apiProj), resolved.StartupProjectPath);
        Assert.Equal(3, resolved.DiscoveredProjects.Length);
    }

    [Fact]
    public void Resolve_SingleProject_UsesSameProjectForStartup()
    {
        var onlyProj = CreateFile("App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk.Web" />
            """);

        var resolver = new ProjectResolver();
        var resolved = resolver.Resolve(_tempRoot);

        Assert.Equal(Path.GetFullPath(onlyProj), resolved.ProjectPath);
        Assert.Equal(Path.GetFullPath(onlyProj), resolved.StartupProjectPath);
    }

    [Fact]
    public void Resolve_ExplicitMissingPath_ThrowsFileNotFound()
    {
        var resolver = new ProjectResolver();

        Assert.Throws<FileNotFoundException>(
            () => resolver.Resolve(_tempRoot, project: "missing/Nope.csproj"));
    }

    [Fact]
    public void Resolve_MissingWorkingDirectory_ThrowsDirectoryNotFound()
    {
        var resolver = new ProjectResolver();
        var missingDir = Path.Combine(_tempRoot, "does-not-exist");

        Assert.Throws<DirectoryNotFoundException>(() => resolver.Resolve(missingDir));
    }

    private string CreateFile(string relativePath, string content)
    {
        var fullPath = Path.Combine(_tempRoot, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);
        return fullPath;
    }
}
