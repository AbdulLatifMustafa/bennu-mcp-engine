using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Sentinel;

namespace CodexEngine.Session;

/// <summary>
/// Singleton service managing and generating developer session snapshots.
/// </summary>
public class SnapshotManager
{
    private readonly CodexConfig _config;
    private readonly TendencyStore _tendencyStore;
    private readonly DebuggingSentinel _sentinel;
    private string? _activeFile;
    private readonly List<string> _recentFiles = new();
    private readonly object _lock = new();

    public SnapshotManager(CodexConfig config, TendencyStore tendencyStore, DebuggingSentinel sentinel)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _tendencyStore = tendencyStore ?? throw new ArgumentNullException(nameof(tendencyStore));
        _sentinel = sentinel ?? throw new ArgumentNullException(nameof(sentinel));
    }

    public void UpdateActiveFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        lock (_lock)
        {
            _activeFile = filePath;
            _recentFiles.RemoveAll(f => f.Equals(filePath, StringComparison.OrdinalIgnoreCase));
            _recentFiles.Insert(0, filePath);
            if (_recentFiles.Count > 10)
            {
                _recentFiles.RemoveAt(_recentFiles.Count - 1);
            }
        }
    }

    public SessionSnapshot CreateSnapshot()
    {
        string projectPath = _config.ProjectPath ?? Directory.GetCurrentDirectory();
        string devScope = CodexConfig.ResolveDeveloperScope(projectPath, _config);

        var tendencies = _tendencyStore.GetTendencyProfile(devScope);
        var struggles = _sentinel.GetStruggles().Select(s => $"{s.FilePath}: {s.Reason}").ToList();

        lock (_lock)
        {
            return new SessionSnapshot(
                ProjectPath: projectPath,
                DeveloperScope: devScope,
                ActiveFile: _activeFile,
                RecentFiles: _recentFiles.ToList(),
                FilteredTendencies: tendencies,
                ActiveStruggles: struggles,
                CreatedAt: DateTime.UtcNow
            );
        }
    }
}
