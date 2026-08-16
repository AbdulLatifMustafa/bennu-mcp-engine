using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodexEngine.Watcher;

/// <summary>
/// BackgroundService monitoring multiple file system paths simultaneously.
/// Supports primary ProjectPath plus any additional WatchPaths from codex.json,
/// CLI --watch-path args, or CODEX_WATCH_PATHS environment variable.
/// Rule 5: IgnoreFilter MUST run FIRST before any processing or hashing.
/// </summary>
public class FileWatcher : BackgroundService
{
    private readonly CodexConfig _config;
    private readonly IgnoreFilter _ignoreFilter;
    private readonly MarkovBehavior _markovBehavior;
    private readonly TendencyStore _tendencyStore;
    private readonly DebuggingSentinel _sentinel;
    private readonly SnapshotManager _snapshotManager;
    private readonly RoslynCodeAnalyzer _analyzer;
    private readonly ILogger<FileWatcher>? _logger;
    private readonly AdaptiveErrorBudget? _errorBudget;
    private readonly UnifiedIntelligencePipeline? _pipeline;

    // One FileSystemWatcher per monitored root directory
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly ConcurrentDictionary<string, Timer> _debounceTimers = new(StringComparer.OrdinalIgnoreCase);
    private string? _lastFile;

    public FileWatcher(
        CodexConfig config,
        IgnoreFilter ignoreFilter,
        MarkovBehavior markovBehavior,
        TendencyStore tendencyStore,
        DebuggingSentinel sentinel,
        SnapshotManager snapshotManager,
        RoslynCodeAnalyzer analyzer,
        UnifiedIntelligencePipeline? pipeline = null,
        ILogger<FileWatcher>? logger = null,
        AdaptiveErrorBudget? errorBudget = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _ignoreFilter = ignoreFilter ?? throw new ArgumentNullException(nameof(ignoreFilter));
        _markovBehavior = markovBehavior ?? throw new ArgumentNullException(nameof(markovBehavior));
        _tendencyStore = tendencyStore ?? throw new ArgumentNullException(nameof(tendencyStore));
        _sentinel = sentinel ?? throw new ArgumentNullException(nameof(sentinel));
        _snapshotManager = snapshotManager ?? throw new ArgumentNullException(nameof(snapshotManager));
        _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
        _pipeline = pipeline;
        _logger = logger;
        _errorBudget = errorBudget;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Collect all paths to watch: primary + additional from WatchPaths
        var allPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string primary = _config.ProjectPath ?? Directory.GetCurrentDirectory();
        if (Directory.Exists(primary))
            allPaths.Add(Path.GetFullPath(primary));

        foreach (var extra in _config.WatchPaths)
        {
            if (!string.IsNullOrWhiteSpace(extra) && Directory.Exists(extra))
                allPaths.Add(Path.GetFullPath(extra));
        }

        if (allPaths.Count == 0)
        {
            _logger?.LogWarning("No valid watch paths found. FileWatcher will not start.");
            return Task.CompletedTask;
        }

        // Start one FileSystemWatcher per root path
        foreach (var watchPath in allPaths)
        {
            StartWatcher(watchPath);
        }

        // Log a single unified summary of all monitored paths
        string pathList = string.Join(", ", allPaths.Select(p => Path.GetFileName(p.TrimEnd(Path.DirectorySeparatorChar))));
        EngineLogStream.Log($"[FileWatcher] Active real-time monitoring on {allPaths.Count} project root(s): {pathList}");

        return Task.CompletedTask;
    }

    private void StartWatcher(string path)
    {
        try
        {
            var watcher = new FileSystemWatcher(path)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName |
                               NotifyFilters.LastWrite |
                               NotifyFilters.Size |
                               NotifyFilters.DirectoryName |
                               NotifyFilters.Attributes |
                               NotifyFilters.CreationTime
            };

            watcher.Changed += OnFileEvent;
            watcher.Created += OnFileEvent;
            watcher.Renamed += OnFileEvent;
            watcher.EnableRaisingEvents = true;

            _watchers.Add(watcher);
            _logger?.LogInformation("FileWatcher started monitoring path '{Path}'.", path);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to initialize FileSystemWatcher for path '{Path}'.", path);
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        // RULE 5: IgnoreFilter ALWAYS runs FIRST
        if (_ignoreFilter.ShouldIgnore(e.FullPath))
            return;

        string currentFile = Path.GetFileName(e.FullPath);
        if (string.IsNullOrWhiteSpace(currentFile)) return;

        // Skip internal temporary files from atomic saves (.tmp, .bak, .swp)
        if (currentFile.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
            currentFile.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ||
            currentFile.EndsWith(".swp", StringComparison.OrdinalIgnoreCase) ||
            currentFile.StartsWith(".~", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string fullPath = e.FullPath;
        WatcherChangeTypes changeType = e.ChangeType;

        // Log immediate OS activity event
        EngineLogStream.Log($"[File Activity] Detected {changeType} on '{currentFile}'");

        // 100ms debounce to collapse rapid duplicate OS events (Created + Changed)
        if (_debounceTimers.TryGetValue(fullPath, out var existingTimer))
            existingTimer.Dispose();

        _debounceTimers[fullPath] = new Timer(_ =>
        {
            _debounceTimers.TryRemove(fullPath, out Timer? _);
            ProcessDebouncedFileEvent(fullPath, currentFile, changeType);
        }, null, 100, Timeout.Infinite);
    }

    private void ProcessDebouncedFileEvent(string fullPath, string currentFile, WatcherChangeTypes changeType)
    {
        try
        {
            EngineLogStream.Log($"[File Analysis] Executing deep 12-Layer analysis for '{currentFile}'");

            _snapshotManager.UpdateActiveFile(fullPath);
            _sentinel.RecordFileAccess(fullPath);

            if (!string.IsNullOrEmpty(_lastFile) && !_lastFile.Equals(fullPath, StringComparison.OrdinalIgnoreCase))
                _markovBehavior.RecordTransition(_lastFile, fullPath);

            _lastFile = fullPath;

            // Deep 12-Layer analysis
            if (File.Exists(fullPath))
            {
                try
                {
                    // Debounce write-lock contention by retrying read up to 3 times on sharing violations
                    string? content = null;
                    int readAttempts = 0;
                    while (readAttempts < 3)
                    {
                        try
                        {
                            content = File.ReadAllText(fullPath);
                            break;
                        }
                        catch (IOException) when (readAttempts < 2)
                        {
                            readAttempts++;
                            Thread.Sleep(50);
                        }
                    }
                    if (content == null)
                    {
                        content = File.ReadAllText(fullPath);
                    }

                    _sentinel.RecordFileEdit(fullPath, ShortHasher.ComputeShortHash(content));

                    string scope = CodexConfig.ResolveDeveloperScope(
                        _config.ProjectPath ?? Directory.GetCurrentDirectory(), _config);

                    if (_pipeline != null)
                    {
                        var report = _pipeline.ProcessFile(fullPath, content, scope);
                        
                        EngineLogStream.Log($"[File Analysis] Deep 12-Layer Analysis complete for '{currentFile}' ({content.Length:N0} bytes)");

                        if (report.SecurityFindings.Count > 0)
                        {
                            EngineLogStream.Log($"[Security Warning] Found {report.SecurityFindings.Count} vulnerability finding(s) in '{currentFile}'");
                            foreach (var finding in report.SecurityFindings)
                            {
                                EngineLogStream.Log($"  ├─ [{finding.Severity}] {finding.RuleId} L{finding.LineNumber}: {finding.Description}");
                                _sentinel.ReportStruggle(fullPath,
                                    $"Security Finding [{finding.RuleId} L{finding.LineNumber}]: {finding.Description}");
                            }
                        }
                        else
                        {
                            EngineLogStream.Log($"[Security Scan] Roslyn & DataFlow Taint Analysis: 0 Security Violations in '{currentFile}'");
                        }

                        int tendencies = _tendencyStore.GetTendencyProfile(scope)?.Count ?? 0;
                        EngineLogStream.Log($"[MCP Context Compiler] Context ready for '{currentFile}' | Active Preferences: {tendencies}");
                    }
                    else if (fullPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    {
                        var result = _analyzer.AnalyzeCode(content);
                        foreach (var pattern in result.StylePatterns)
                            _tendencyStore.Observe(scope, pattern, accepted: true);

                        foreach (var finding in result.SecurityFindings)
                        {
                            _sentinel.ReportStruggle(fullPath,
                                $"Security Finding [{finding.RuleId} L{finding.LineNumber}]: {finding.Description}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Error analyzing file '{File}' during FileWatcher event.", fullPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Fatal error in ProcessDebouncedFileEvent for '{File}'.", fullPath);
        }
    }

    public override void Dispose()
    {
        foreach (var watcher in _watchers)
        {
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            catch { /* Suppress disposal errors */ }
        }
        _watchers.Clear();
        base.Dispose();
    }
}
