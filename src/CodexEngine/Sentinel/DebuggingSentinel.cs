using System.Collections.Concurrent;
using System.Text.Json;
using CodexEngine.Core;
using CodexEngine.Persistence;

namespace CodexEngine.Sentinel;

/// <summary>
/// Represents a recorded developer struggle signal.
/// </summary>
public record StruggleSignal(
    string FilePath,
    string Reason,
    DateTime Timestamp
);

/// <summary>
/// Metric record representing overall struggle intensity and active signals status.
/// </summary>
public record StruggleIntensityRecord(
    IReadOnlyList<string> ActiveSignals,
    double SessionMinutes,
    double StruggleIntensity,
    bool IsHighStruggle
);

/// <summary>
/// Configurable thresholds for DebuggingSentinel signal detection.
/// </summary>
public class SentinelThresholds
{
    public int RapidFileSwitchingThreshold { get; set; } = 4;
    public int RapidFileSwitchingWindowSeconds { get; set; } = 60;
    public int RepeatedReopenThreshold { get; set; } = 3;
    public int RepeatedReopenWindowSeconds { get; set; } = 180;
    public int RapidUndoRedoThreshold { get; set; } = 3;
    public int RapidUndoRedoWindowSeconds { get; set; } = 120;
    public double HighStruggleIntensityThreshold { get; set; } = 0.5;
}

/// <summary>
/// Singleton service monitoring developer struggle signals (edits, undos, repeated rejections).
/// MUST ONLY report struggle signals, NEVER suggest solutions.
/// Design rationale: Advanced struggle monitor calculates clamped intensity <= 1.0 with 5-minute minimum session duration to prevent startup false positives.
/// </summary>
public class DebuggingSentinel
{
    private readonly SentinelThresholds _thresholds;
    private readonly ConcurrentBag<StruggleSignal> _struggles = new();
    private readonly ConcurrentBag<(string FilePath, DateTime Timestamp)> _fileAccesses = new();
    private readonly ConcurrentBag<(string FilePath, string ContentHash, DateTime Timestamp)> _fileEdits = new();
    private DateTime _sessionStartTime = DateTime.UtcNow;

    private readonly AdaptiveErrorBudget? _errorBudget;

    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;
    private readonly Mcp.ServerContext? _serverContext;
    private readonly string _scope;

    public DebuggingSentinel()
        : this(config: null, thresholds: null, errorBudget: null, writeBatcher: null, database: null, serverContext: null)
    {
    }

    public DebuggingSentinel(CodexConfig? config, AdaptiveErrorBudget? errorBudget = null)
        : this(config, thresholds: null, errorBudget: errorBudget, writeBatcher: null, database: null, serverContext: null)
    {
    }

    public DebuggingSentinel(SentinelThresholds? thresholds, AdaptiveErrorBudget? errorBudget = null)
        : this(config: null, thresholds: thresholds, errorBudget: errorBudget, writeBatcher: null, database: null, serverContext: null)
    {
    }

    public DebuggingSentinel(
        CodexConfig? config,
        SentinelThresholds? thresholds,
        AdaptiveErrorBudget? errorBudget = null,
        WriteBatcher? writeBatcher = null,
        Database? database = null,
        Mcp.ServerContext? serverContext = null)
    {
        _errorBudget  = errorBudget;
        _writeBatcher = writeBatcher;
        _database     = database;
        _serverContext = serverContext;
        _scope        = config?.DeveloperScopeOverride ?? "default";

        if (thresholds != null)
        {
            _thresholds = thresholds;
        }
        else
        {
            string path = config?.ProjectPath ?? Directory.GetCurrentDirectory();
            _thresholds = LoadThresholds(path, _errorBudget);
        }

        LoadFromDatabase();
    }

    /// <summary>
    /// Sets or resets the session start time (useful for unit testing session minutes).
    /// </summary>
    public void SetSessionStartTime(DateTime startTime)
    {
        _sessionStartTime = startTime;
    }

    /// <summary>
    /// Reports a struggle signal for a file.
    /// </summary>
    public void ReportStruggle(string filePath, string reason, DateTime? timestamp = null)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        var signal = new StruggleSignal(
            filePath.Trim(),
            string.IsNullOrWhiteSpace(reason) ? "Unspecified struggle" : reason.Trim(),
            timestamp ?? DateTime.UtcNow
        );
        _struggles.Add(signal);

        // Persist to SQLite
        _writeBatcher?.Enqueue(new RecordStruggleSignalOp(
            Guid.NewGuid().ToString("N")[..8],
            _scope,
            signal.FilePath,
            signal.Reason,
            0.0,   // intensity computed separately via GetStruggleIntensityMetric
            signal.Timestamp
        ));

        // Proactively notify MCP of struggle changes
        if (_serverContext != null)
        {
            _ = _serverContext.NotifyResourceChangedAsync("sentinel://struggling");
            _ = _serverContext.NotifyResourceChangedAsync("struggling://active-streak");
        }
    }

    /// <summary>
    /// Records file access/opening event and evaluates file switching, reopen, and docs/wiki signals.
    /// </summary>
    public void RecordFileAccess(string filePath, DateTime? timestamp = null)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        var now = timestamp ?? DateTime.UtcNow;
        string normalizedPath = filePath.Trim();
        _fileAccesses.Add((normalizedPath, now));

        // 1) RapidFileSwitching: > 4 distinct files switched within 60s
        var rfsCutoff = now.AddSeconds(-_thresholds.RapidFileSwitchingWindowSeconds);
        var recentAccesses = _fileAccesses.Where(a => a.Timestamp >= rfsCutoff).ToList();
        int distinctFiles = recentAccesses.Select(a => a.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        if (distinctFiles > _thresholds.RapidFileSwitchingThreshold)
        {
            ReportStruggle(normalizedPath, "RapidFileSwitching", now);
        }

        // 2) RepeatedReopen: opening same file > 3 times within 3 mins
        var rrCutoff = now.AddSeconds(-_thresholds.RepeatedReopenWindowSeconds);
        int fileReopenCount = recentAccesses
            .Where(a => a.Timestamp >= rrCutoff && a.FilePath.Equals(normalizedPath, StringComparison.OrdinalIgnoreCase))
            .Count();
        if (fileReopenCount > _thresholds.RepeatedReopenThreshold)
        {
            ReportStruggle(normalizedPath, "RepeatedReopen", now);
        }

        // 3) DocsWikiVisits: opening markdown/docs files (.md, docs/, wiki/)
        if (IsDocsOrWikiFile(normalizedPath))
        {
            ReportStruggle(normalizedPath, "DocsWikiVisits", now);
        }
    }

    /// <summary>
    /// Records file content edit hash and detects rapid undo/redo hash oscillations within 2 mins.
    /// </summary>
    public void RecordFileEdit(string filePath, string contentHash, DateTime? timestamp = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(contentHash)) return;

        var now = timestamp ?? DateTime.UtcNow;
        string normalizedPath = filePath.Trim();
        string hash = contentHash.Trim();
        _fileEdits.Add((normalizedPath, hash, now));

        // 4) RapidUndoRedo: rapid hash oscillation within 2 mins
        var rurCutoff = now.AddSeconds(-_thresholds.RapidUndoRedoWindowSeconds);
        var fileHashes = _fileEdits
            .Where(e => e.Timestamp >= rurCutoff && e.FilePath.Equals(normalizedPath, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.Timestamp)
            .Select(e => e.ContentHash)
            .ToList();

        if (HasHashOscillation(fileHashes))
        {
            ReportStruggle(normalizedPath, "RapidUndoRedo", now);
        }
    }

    /// <summary>
    /// Checks if a file path points to documentation or wiki files (.md, docs/, wiki/).
    /// </summary>
    public static bool IsDocsOrWikiFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return false;

        string normalized = filePath.Replace('\\', '/').ToLowerInvariant();
        if (normalized.EndsWith(".md") || normalized.EndsWith(".markdown")) return true;
        if (normalized.Contains("/docs/") || normalized.StartsWith("docs/") || normalized.Equals("docs")) return true;
        if (normalized.Contains("/wiki/") || normalized.StartsWith("wiki/") || normalized.Equals("wiki")) return true;

        return false;
    }

    private static bool HasHashOscillation(IReadOnlyList<string> hashes)
    {
        if (hashes.Count < 3) return false;

        for (int i = 2; i < hashes.Count; i++)
        {
            // Rapid edit-undo oscillation occurs when consecutive edits toggle A -> B -> A
            if (hashes[i].Equals(hashes[i - 2], StringComparison.Ordinal) &&
                !hashes[i].Equals(hashes[i - 1], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if a given file has recent struggle signals (within the last 30 minutes).
    /// </summary>
    public bool IsStruggling(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return false;

        var cutoff = DateTime.UtcNow.AddMinutes(-30);
        return _struggles.Any(s => s.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase) && s.Timestamp >= cutoff);
    }

    /// <summary>
    /// Returns all recorded active struggle signals within the last 60 minutes.
    /// </summary>
    public IReadOnlyList<StruggleSignal> GetStruggles(DateTime? now = null)
    {
        var currentTime = now ?? DateTime.UtcNow;
        var cutoff = currentTime.AddMinutes(-60);
        return _struggles.Where(s => s.Timestamp >= cutoff).OrderByDescending(s => s.Timestamp).ToList();
    }

    /// <summary>
    /// Calculates the Clamped Struggle Intensity metric:
    /// min(1.0, activeSignalsCount / max(5.0, sessionMinutes))
    /// Formula: Clamped Intensity = min(1.0, activeSignalsCount / max(5.0, sessionMinutes))
    /// </summary>
    public StruggleIntensityRecord GetStruggleIntensityMetric(DateTime? now = null)
    {
        var currentTime = now ?? DateTime.UtcNow;
        double sessionMinutes = (currentTime - _sessionStartTime).TotalMinutes;
        if (sessionMinutes < 0) sessionMinutes = 0;

        var struggles = GetStruggles(currentTime);
        var activeSignals = struggles.Select(s => s.Reason).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        int activeSignalsCount = struggles.Count;

        double denominator = Math.Max(5.0, sessionMinutes);
        double intensity = Math.Min(1.0, activeSignalsCount / denominator);
        bool isHighStruggle = intensity >= _thresholds.HighStruggleIntensityThreshold;

        return new StruggleIntensityRecord(
            ActiveSignals: activeSignals,
            SessionMinutes: sessionMinutes,
            StruggleIntensity: intensity,
            IsHighStruggle: isHighStruggle
        );
    }

    /// <summary>
    /// Clears recorded struggles for a specific file or all files.
    /// </summary>
    public void ClearStruggles(string? filePath = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            _struggles.Clear();
            _fileAccesses.Clear();
            _fileEdits.Clear();
            return;
        }

        var itemsToKeep = _struggles.Where(s => !s.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase)).ToList();
        _struggles.Clear();
        foreach (var item in itemsToKeep)
        {
            _struggles.Add(item);
        }
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    private void LoadFromDatabase()
    {
        if (_database == null) return;

        try
        {
            using var connection = _database.CreateConnection();
            connection.Open();
            using var cmd = connection.CreateCommand();
            // Load last 60 minutes of struggle signals to restore recent context
            cmd.CommandText = @"
                SELECT file_path, signal_type, recorded_at
                FROM   struggle_signals
                WHERE  recorded_at >= @cutoff
                ORDER  BY recorded_at DESC;";
            cmd.Parameters.AddWithValue("@cutoff", DateTime.UtcNow.AddHours(-1).ToString("o"));
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string filePath   = reader.GetString(0);
                string signalType = reader.GetString(1);
                DateTime ts       = DateTime.TryParse(reader.GetString(2), out var dt) ? dt : DateTime.UtcNow;
                _struggles.Add(new StruggleSignal(filePath, signalType, ts));
            }
        }
        catch { /* tolerate missing table on first start */ }
    }

    private static SentinelThresholds LoadThresholds(string projectPath, AdaptiveErrorBudget? errorBudget = null)

    {
        var thresholds = new SentinelThresholds();
        string configPath = Path.Combine(projectPath, "codex.json");

        if (!File.Exists(configPath))
        {
            return thresholds;
        }

        try
        {
            string json = File.ReadAllText(configPath);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("sentinel", out var sentinelElem) || root.TryGetProperty("Sentinel", out sentinelElem))
            {
                root = sentinelElem;
            }

            if (TryGetIntProperty(root, "rapidFileSwitchingThreshold", out int rfsThreshold) ||
                TryGetIntProperty(root, "RapidFileSwitchingThreshold", out rfsThreshold))
            {
                thresholds.RapidFileSwitchingThreshold = rfsThreshold;
            }

            if (TryGetIntProperty(root, "rapidFileSwitchingWindowSeconds", out int rfsWin) ||
                TryGetIntProperty(root, "RapidFileSwitchingWindowSeconds", out rfsWin))
            {
                thresholds.RapidFileSwitchingWindowSeconds = rfsWin;
            }

            if (TryGetIntProperty(root, "repeatedReopenThreshold", out int rrThreshold) ||
                TryGetIntProperty(root, "RepeatedReopenThreshold", out rrThreshold))
            {
                thresholds.RepeatedReopenThreshold = rrThreshold;
            }

            if (TryGetIntProperty(root, "repeatedReopenWindowSeconds", out int rrWin) ||
                TryGetIntProperty(root, "RepeatedReopenWindowSeconds", out rrWin))
            {
                thresholds.RepeatedReopenWindowSeconds = rrWin;
            }

            if (TryGetIntProperty(root, "rapidUndoRedoThreshold", out int rurThreshold) ||
                TryGetIntProperty(root, "RapidUndoRedoThreshold", out rurThreshold))
            {
                thresholds.RapidUndoRedoThreshold = rurThreshold;
            }

            if (TryGetIntProperty(root, "rapidUndoRedoWindowSeconds", out int rurWin) ||
                TryGetIntProperty(root, "RapidUndoRedoWindowSeconds", out rurWin))
            {
                thresholds.RapidUndoRedoWindowSeconds = rurWin;
            }

            if (TryGetDoubleProperty(root, "highStruggleIntensityThreshold", out double hsiVal) ||
                TryGetDoubleProperty(root, "HighStruggleIntensityThreshold", out hsiVal))
            {
                thresholds.HighStruggleIntensityThreshold = hsiVal;
            }
        }
        catch (Exception ex)
        {
            errorBudget?.RecordFailure("DebuggingSentinel", ex);
        }

        return thresholds;
    }

    private static bool TryGetIntProperty(JsonElement element, string propertyName, out int value)
    {
        value = 0;
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(propertyName, out var prop))
        {
            return prop.TryGetInt32(out value);
        }
        return false;
    }

    private static bool TryGetDoubleProperty(JsonElement element, string propertyName, out double value)
    {
        value = 0;
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(propertyName, out var prop))
        {
            return prop.TryGetDouble(out value);
        }
        return false;
    }
}

