namespace EfDiagMcp.Execution;

/// <summary>
/// Resolved EF Core target project and startup project paths.
/// </summary>
public sealed record ResolvedProjects(
    string WorkingDirectory,
    string? ProjectPath,
    string? StartupProjectPath,
    string[] DiscoveredProjects);

/// <summary>
/// Auto-detects <c>*.csproj</c> files for EF Core migrations/data and startup projects
/// within a workspace directory, or validates explicitly supplied paths.
/// </summary>
public sealed class ProjectResolver
{
    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin",
        "obj",
        ".git",
        ".vs",
        ".vscode",
        ".idea",
        "node_modules",
        "artifacts",
        "packages"
    };

    /// <summary>
    /// Resolves project and startup project paths relative to <paramref name="workingDirectory"/>.
    /// </summary>
    public ResolvedProjects Resolve(
        string? workingDirectory = null,
        string? project = null,
        string? startupProject = null)
    {
        var baseDir = Path.GetFullPath(
            string.IsNullOrWhiteSpace(workingDirectory)
                ? Directory.GetCurrentDirectory()
                : workingDirectory);

        if (!Directory.Exists(baseDir))
        {
            throw new DirectoryNotFoundException($"Working directory not found: {baseDir}");
        }

        var discovered = FindCsprojFiles(baseDir);

        string? resolvedProject = ResolveExplicitPath(baseDir, project, "project");
        string? resolvedStartup = ResolveExplicitPath(baseDir, startupProject, "startupProject");

        if (resolvedProject is null)
        {
            resolvedProject = AutoDetectDataProject(discovered);
        }

        if (resolvedStartup is null)
        {
            resolvedStartup = AutoDetectStartupProject(discovered) ?? resolvedProject;
        }

        return new ResolvedProjects(
            WorkingDirectory: baseDir,
            ProjectPath: resolvedProject,
            StartupProjectPath: resolvedStartup,
            DiscoveredProjects: discovered);
    }

    private static string? ResolveExplicitPath(string baseDir, string? path, string paramName)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var fullPath = Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(baseDir, path));

        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            throw new FileNotFoundException($"Specified {paramName} path does not exist: {fullPath}");
        }

        return fullPath;
    }

    private static string[] FindCsprojFiles(string root)
    {
        var results = new List<string>();
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            try
            {
                foreach (var file in Directory.EnumerateFiles(current, "*.csproj", SearchOption.TopDirectoryOnly))
                {
                    results.Add(Path.GetFullPath(file));
                }

                foreach (var dir in Directory.EnumerateDirectories(current))
                {
                    var name = Path.GetFileName(dir);
                    if (!IgnoredDirectories.Contains(name))
                    {
                        stack.Push(dir);
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Skip unreadable subdirectories during discovery.
            }
        }

        results.Sort(StringComparer.OrdinalIgnoreCase);
        return [.. results];
    }

    private static string? AutoDetectDataProject(string[] projects)
    {
        if (projects.Length == 0)
        {
            return null;
        }

        if (projects.Length == 1)
        {
            return projects[0];
        }

        var scored = projects
            .Select(path => (Path: path, Content: SafeReadAllText(path)))
            .Where(p => !IsTestProject(p.Path, p.Content))
            .Select(p => (p.Path, Score: ScoreDataProject(p.Path, p.Content)))
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return scored.Count > 0 && scored[0].Score > 0 ? scored[0].Path : null;
    }

    private static string? AutoDetectStartupProject(string[] projects)
    {
        if (projects.Length == 0)
        {
            return null;
        }

        if (projects.Length == 1)
        {
            return projects[0];
        }

        var scored = projects
            .Select(path => (Path: path, Content: SafeReadAllText(path)))
            .Where(p => !IsTestProject(p.Path, p.Content))
            .Select(p => (p.Path, Score: ScoreStartupProject(p.Path, p.Content)))
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return scored.Count > 0 && scored[0].Score > 0 ? scored[0].Path : null;
    }

    private static int ScoreDataProject(string path, string content)
    {
        var score = 0;
        var fileName = Path.GetFileNameWithoutExtension(path);

        if (content.Contains("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase))
        {
            score += 10;
        }

        if (content.Contains("Microsoft.EntityFrameworkCore.Design", StringComparison.OrdinalIgnoreCase))
        {
            score += 5;
        }

        if (fileName.Contains("Infrastructure", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Persistence", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Data", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Db", StringComparison.OrdinalIgnoreCase))
        {
            score += 3;
        }

        var dir = Path.GetDirectoryName(path);
        if (dir is not null && Directory.Exists(Path.Combine(dir, "Migrations")))
        {
            score += 8;
        }

        return score;
    }

    private static int ScoreStartupProject(string path, string content)
    {
        var score = 0;
        var fileName = Path.GetFileNameWithoutExtension(path);

        if (content.Contains("Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase))
        {
            score += 10;
        }

        if (content.Contains("<OutputType>Exe</OutputType>", StringComparison.OrdinalIgnoreCase))
        {
            score += 6;
        }

        if (content.Contains("Microsoft.EntityFrameworkCore.Design", StringComparison.OrdinalIgnoreCase))
        {
            score += 4;
        }

        if (fileName.Contains("Api", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Web", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Host", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Server", StringComparison.OrdinalIgnoreCase))
        {
            score += 3;
        }

        return score;
    }

    private static bool IsTestProject(string path, string content)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        return content.Contains("<IsTestProject>true</IsTestProject>", StringComparison.OrdinalIgnoreCase)
            || content.Contains("Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".Test", StringComparison.OrdinalIgnoreCase);
    }

    private static string SafeReadAllText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }
}
