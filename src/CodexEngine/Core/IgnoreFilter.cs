using System.Text;
using System.Text.RegularExpressions;

namespace CodexEngine.Core;

/// <summary>
/// Fast path filtering engine checking default build artifacts and project .gitignore rules.
/// Must be invoked BEFORE any file hashing or session processing.
/// Design rationale: Executing IgnoreFilter first prevents CPU, I/O, and RAM overhead on build artifacts and temporary folders.
/// </summary>
public class IgnoreFilter
{
    private static readonly HashSet<string> DefaultIgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "node_modules", ".git", ".vs", ".codex", "packages", "dist", "build", "tests", "test"
    };

    private readonly string _projectRoot;
    private readonly AdaptiveErrorBudget? _errorBudget;
    private readonly List<GitIgnorePattern> _gitIgnorePatterns = new();

    public IgnoreFilter(string projectRoot, AdaptiveErrorBudget? errorBudget = null)
    {
        _projectRoot = Path.GetFullPath(projectRoot);
        _errorBudget = errorBudget;
        LoadGitIgnore();
    }

    public IgnoreFilter(CodexConfig config, AdaptiveErrorBudget? errorBudget = null) : this(config.ProjectPath ?? Directory.GetCurrentDirectory(), errorBudget)
    {
    }

    private void LoadGitIgnore()
    {
        string gitIgnorePath = Path.Combine(_projectRoot, ".gitignore");
        if (!File.Exists(gitIgnorePath))
        {
            return;
        }

        try
        {
            string[] lines = File.ReadAllLines(gitIgnorePath);
            foreach (var rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                {
                    continue;
                }

                bool isNegated = false;
                if (line.StartsWith('!'))
                {
                    isNegated = true;
                    line = line[1..].Trim();
                }

                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }

                _gitIgnorePatterns.Add(new GitIgnorePattern(line, isNegated));
            }
        }
        catch (Exception ex)
        {
            _errorBudget?.RecordFailure("IgnoreFilter", ex);
        }
    }

    /// <summary>
    /// Checks if a file or directory path should be ignored.
    /// MUST execute before any hashing or processing.
    /// </summary>
    public bool ShouldIgnore(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return true;
        }

        string fullPath = Path.IsPathRooted(path) ? Path.GetFullPath(path) : Path.GetFullPath(Path.Combine(_projectRoot, path));
        string relativePath = Path.GetRelativePath(_projectRoot, fullPath).Replace('\\', '/');
        bool isInsideProject = !relativePath.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relativePath);

        if (relativePath == ".")
        {
            return false;
        }

        // 1. Check default ignored directory names on project-relative path (if inside project) or raw path (for synthetic paths)
        string pathToScan = isInsideProject ? relativePath : path;
        string[] segments = pathToScan.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            if (DefaultIgnoredDirectories.Contains(segment) ||
                segment.Contains(".Tests", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("tests", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("test", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (!isInsideProject)
        {
            return false;
        }

        // 2. Check parsed .gitignore pattern rules
        bool ignored = false;
        foreach (var pattern in _gitIgnorePatterns)
        {
            if (pattern.IsMatch(relativePath))
            {
                ignored = !pattern.IsNegated;
            }
        }

        return ignored;
    }

    private sealed class GitIgnorePattern
    {
        public bool IsNegated { get; }
        private readonly Regex _regex;

        public GitIgnorePattern(string pattern, bool isNegated)
        {
            IsNegated = isNegated;
            _regex = CompileGlobToRegex(pattern);
        }

        public bool IsMatch(string relativePath)
        {
            return _regex.IsMatch(relativePath);
        }

        private static Regex CompileGlobToRegex(string pattern)
        {
            bool isDirectoryOnly = pattern.EndsWith('/');
            if (isDirectoryOnly)
            {
                pattern = pattern[..^1];
            }

            bool matchRootOnly = pattern.StartsWith('/');
            if (matchRootOnly)
            {
                pattern = pattern[1..];
            }

            var sb = new StringBuilder();
            sb.Append(matchRootOnly ? "^" : "(^|/)");

            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i];
                if (c == '*')
                {
                    if (i + 1 < pattern.Length && pattern[i + 1] == '*')
                    {
                        sb.Append(".*");
                        i++;
                    }
                    else
                    {
                        sb.Append("[^/]*");
                    }
                }
                else if (c == '?')
                {
                    sb.Append("[^/]");
                }
                else if (c == '.')
                {
                    sb.Append("\\.");
                }
                else
                {
                    sb.Append(Regex.Escape(c.ToString()));
                }
            }

            sb.Append("(/.*|$)");

            return new Regex(sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }
    }
}
