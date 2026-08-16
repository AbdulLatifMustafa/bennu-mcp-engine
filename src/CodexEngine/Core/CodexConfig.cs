namespace CodexEngine.Core;

/// <summary>
/// Holds configuration settings for the Codex Engine daemon.
/// Design rationale: Configuration class manages project path resolution and developer scope tracking across sessions.
/// </summary>
public class CodexConfig
{
    public string? ProjectPath { get; set; }
    public string? DeveloperScopeOverride { get; set; }

    /// <summary>
    /// Additional paths to watch beyond the primary ProjectPath.
    /// Populated by ResolveWatchPaths and injected into FileWatcher.
    /// </summary>
    public List<string> WatchPaths { get; set; } = new();

    /// <summary>
    /// Resolves the primary project path from CLI args, codex.json, CODEX_PROJECT_PATH env var,
    /// or current directory (climbing up to find .git / .sln / codex.json).
    /// </summary>
    public static string ResolveProjectPath(string[] args)
    {
        if (args != null && args.Length > 0)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--project-path", StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
                        return Path.GetFullPath(args[i + 1]);
                }
                else if (args[i].StartsWith("--project-path=", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = args[i].Split('=', 2);
                    if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
                        return Path.GetFullPath(parts[1]);
                }
            }
        }

        string currentDir = Directory.GetCurrentDirectory();
        bool foundProjectRoot = false;
        string? tempDir = currentDir;
        while (!string.IsNullOrEmpty(tempDir))
        {
            if (Directory.Exists(Path.Combine(tempDir, ".git")) ||
                Directory.GetFiles(tempDir, "*.sln").Any() ||
                File.Exists(Path.Combine(tempDir, "codex.json")))
            {
                currentDir = tempDir;
                foundProjectRoot = true;
                break;
            }
            tempDir = Path.GetDirectoryName(tempDir);
        }

        string configFilePath = Path.Combine(currentDir, "codex.json");
        if (File.Exists(configFilePath))
        {
            try
            {
                string json = File.ReadAllText(configFilePath);
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("projectPath", out var elem) ||
                    doc.RootElement.TryGetProperty("ProjectPath", out elem))
                {
                    string? val = elem.GetString();
                    if (!string.IsNullOrWhiteSpace(val))
                        return Path.GetFullPath(val);
                }
            }
            catch (Exception ex) { EngineLogStream.Log($"[Config] Failed to parse codex.json for project path: {ex.Message}"); }
        }

        string? envPath = Environment.GetEnvironmentVariable("CODEX_PROJECT_PATH");
        if (!string.IsNullOrWhiteSpace(envPath))
            return Path.GetFullPath(envPath);

        // If current directory climbing did not locate a project root (e.g. running from binary dir),
        // try to auto-detect the most recently active workspace from IDE workspace storage
        if (!foundProjectRoot)
        {
            string? detectedProject = WorkspaceDetector.DetectMostRecentWorkspace();
            if (!string.IsNullOrWhiteSpace(detectedProject) && Directory.Exists(detectedProject))
            {
                return Path.GetFullPath(detectedProject);
            }
        }

        return Path.GetFullPath(currentDir);
    }

    /// <summary>
    /// Resolves ALL watch paths including the primary ProjectPath plus any additional paths.
    /// Sources (in priority order):
    ///   1. primaryPath (always included)
    ///   2. CLI --watch-path args (can be specified multiple times)
    ///   3. codex.json "watchPaths": ["C:\\path1", "C:\\path2"] array
    ///   4. CODEX_WATCH_PATHS env var (semicolon-separated)
    /// All paths are deduplicated and validated (must exist on disk).
    /// </summary>
    public static List<string> ResolveWatchPaths(string[] args, string primaryPath)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Always include the primary project path
        if (!string.IsNullOrWhiteSpace(primaryPath) && Directory.Exists(primaryPath))
            paths.Add(Path.GetFullPath(primaryPath));

        // 1. CLI --watch-path args
        if (args != null)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--watch-path", StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
                    {
                        string p = Path.GetFullPath(args[i + 1]);
                        if (Directory.Exists(p)) paths.Add(p);
                    }
                }
                else if (args[i].StartsWith("--watch-path=", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = args[i].Split('=', 2);
                    if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
                    {
                        string p = Path.GetFullPath(parts[1]);
                        if (Directory.Exists(p)) paths.Add(p);
                    }
                }
            }
        }

        // 2. codex.json "watchPaths" array
        string configFilePath = Path.Combine(
            string.IsNullOrWhiteSpace(primaryPath) ? Directory.GetCurrentDirectory() : primaryPath,
            "codex.json");

        if (File.Exists(configFilePath))
        {
            try
            {
                string json = File.ReadAllText(configFilePath);
                using var doc = System.Text.Json.JsonDocument.Parse(json);

                if (doc.RootElement.TryGetProperty("watchPaths", out var watchPathsElem) &&
                    watchPathsElem.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var item in watchPathsElem.EnumerateArray())
                    {
                        string? val = item.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            string p = Path.GetFullPath(val);
                            if (Directory.Exists(p)) paths.Add(p);
                        }
                    }
                }
            }
            catch (Exception ex) { EngineLogStream.Log($"[Config] Failed to parse codex.json for watch paths: {ex.Message}"); }
        }

        // 3. CODEX_WATCH_PATHS env var (semicolon-separated)
        string? envWatchPaths = Environment.GetEnvironmentVariable("CODEX_WATCH_PATHS");
        if (!string.IsNullOrWhiteSpace(envWatchPaths))
        {
            foreach (var segment in envWatchPaths.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = segment.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    string p = Path.GetFullPath(trimmed);
                    if (Directory.Exists(p)) paths.Add(p);
                }
            }
        }

        return paths.ToList();
    }

    /// <summary>
    /// Resolves developer scope, prioritizing manual override over Git config user.email.
    /// Design rationale: Developer email scope prevents mixing developer preferences when working on shared repositories.
    /// </summary>
    public static string ResolveDeveloperScope(string repoPath, CodexConfig? config)
    {
        if (!string.IsNullOrWhiteSpace(config?.DeveloperScopeOverride))
            return config.DeveloperScopeOverride.Trim();

        try
        {
            if (!string.IsNullOrWhiteSpace(repoPath) && LibGit2Sharp.Repository.IsValid(repoPath))
            {
                using var repo = new LibGit2Sharp.Repository(repoPath);
                string? email = repo.Config.Get<string>("user.email")?.Value;
                if (!string.IsNullOrWhiteSpace(email))
                    return email.Trim().ToLowerInvariant();
            }
        }
        catch (Exception ex) { EngineLogStream.Log($"[Config] LibGit2Sharp scope resolution failed: {ex.Message}"); }

        return "default";
    }
}
