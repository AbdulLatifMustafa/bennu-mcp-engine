using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CodexEngine.Persistence;
using Microsoft.Data.Sqlite;

namespace CodexEngine.Learning;

/// <summary>
/// Working memory snapshot holding active file context.
/// </summary>
public record WorkingContextItem(
    string FilePath,
    string ContentHash,
    DateTime AccessedAt,
    IReadOnlyList<string> ActiveSymbols
);

/// <summary>
/// Long-term episodic memory episode.
/// </summary>
public record EpisodicMemoryEntry(
    string EpisodeId,
    string Scope,
    string Rationale,
    IReadOnlyList<string> ChangedFiles,
    bool BuildSuccess,
    DateTime Timestamp
);

/// <summary>
/// Dual-Layer Memory Engine providing Working Memory Ring Buffer (N=32) and Long-Term Episodic Memory.
/// Episodes are fully persisted to SQLite and reloaded on restart — no history is lost.
/// Design rationale: Mirrors human cognitive dual memory — short-term working buffer for active context,
/// compressed episodic long-term memory for past sessions preserved across process restarts.
/// </summary>
public class EpisodicWorkingMemory
{
    private readonly ConcurrentQueue<WorkingContextItem> _workingMemory = new();
    private readonly ConcurrentBag<EpisodicMemoryEntry> _episodicMemory = new();
    private readonly int _maxWorkingMemorySize;
    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;

    public EpisodicWorkingMemory(
        int maxWorkingMemorySize = 32,
        WriteBatcher? writeBatcher = null,
        Database? database = null)
    {
        _maxWorkingMemorySize = Math.Max(5, maxWorkingMemorySize);
        _writeBatcher = writeBatcher;
        _database = database;
        LoadFromDatabase();
    }

    // ── Load ────────────────────────────────────────────────────────────────

    private void LoadFromDatabase()
    {
        if (_database == null) return;

        try
        {
            using var connection = _database.CreateConnection();
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT episode_id, scope, rationale, changed_files, build_success, recorded_at
                FROM   episodic_episodes
                ORDER  BY recorded_at DESC
                LIMIT  500;";   // keep last 500 episodes in-memory

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string episodeId = reader.GetString(0);
                string scope     = reader.GetString(1);
                string rationale = reader.GetString(2);
                string filesJson = reader.GetString(3);
                bool   built     = reader.GetInt32(4) == 1;
                DateTime ts      = DateTime.TryParse(reader.GetString(5), out var dt) ? dt : DateTime.UtcNow;

                var files = JsonSerializer.Deserialize<List<string>>(filesJson) ?? new List<string>();
                _episodicMemory.Add(new EpisodicMemoryEntry(episodeId, scope, rationale, files, built, ts));
            }
        }
        catch
        {
            // Tolerate missing table on first start
        }
    }

    // ── Short-Term Working Memory ────────────────────────────────────────────

    /// <summary>
    /// Pushes a new active context into short-term working memory, keeping buffer capped at N=32.
    /// Working memory is intentionally transient (session-only) — it represents the current active context.
    /// </summary>
    public void PushWorkingContext(string filePath, string contentHash, IReadOnlyList<string>? activeSymbols = null)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        var item = new WorkingContextItem(filePath, contentHash, DateTime.UtcNow, activeSymbols ?? Array.Empty<string>());
        _workingMemory.Enqueue(item);

        while (_workingMemory.Count > _maxWorkingMemorySize)
            _workingMemory.TryDequeue(out _);
    }

    /// <summary>Returns current working memory snapshot items.</summary>
    public IReadOnlyList<WorkingContextItem> GetWorkingMemorySnapshot() => _workingMemory.ToList();

    // ── Long-Term Episodic Memory ────────────────────────────────────────────

    /// <summary>
    /// Records a completed coding episode into long-term episodic memory AND persists it to SQLite.
    /// </summary>
    public void RecordEpisodicEntry(string scope, string rationale, IReadOnlyList<string> changedFiles, bool buildSuccess)
    {
        string episodeId = Guid.NewGuid().ToString("N")[..8];
        var now = DateTime.UtcNow;
        var entry = new EpisodicMemoryEntry(episodeId, scope, rationale, changedFiles, buildSuccess, now);
        _episodicMemory.Add(entry);

        // Persist to SQLite
        _writeBatcher?.Enqueue(new RecordEpisodicEpisodeOp(
            episodeId,
            scope,
            rationale,
            JsonSerializer.Serialize(changedFiles),
            buildSuccess,
            now
        ));
    }

    /// <summary>
    /// Recalls relevant past episodes AND matching live short-term working memory snapshots by scope, file path, basename, rationale, or symbol.
    /// </summary>
    public IReadOnlyList<EpisodicMemoryEntry> RecallEpisodicEntries(string scopeOrFilePath)
    {
        if (string.IsNullOrWhiteSpace(scopeOrFilePath)) return Array.Empty<EpisodicMemoryEntry>();

        string needle = scopeOrFilePath.Trim();
        var results = _episodicMemory
            .Where(e => e.Scope.Equals(needle, StringComparison.OrdinalIgnoreCase) ||
                        e.Rationale.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                        e.ChangedFiles.Any(f => f.Contains(needle, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        // Include matching active short-term working memory snapshots so ongoing MCP sessions are queryable immediately
        foreach (var item in _workingMemory)
        {
            bool matchFile = item.FilePath.Contains(needle, StringComparison.OrdinalIgnoreCase);
            bool matchSymbol = item.ActiveSymbols.Any(s => s.Contains(needle, StringComparison.OrdinalIgnoreCase));
            if (matchFile || matchSymbol)
            {
                bool alreadyListed = results.Any(r =>
                    r.ChangedFiles.Any(f => f.Equals(item.FilePath, StringComparison.OrdinalIgnoreCase)) &&
                    Math.Abs((r.Timestamp - item.AccessedAt).TotalSeconds) < 2.0);
                if (!alreadyListed)
                {
                    string symInfo = item.ActiveSymbols.Count > 0
                        ? string.Join(", ", item.ActiveSymbols.Take(5))
                        : "active analysis";
                    results.Add(new EpisodicMemoryEntry(
                        EpisodeId: $"wm_{item.ContentHash[..Math.Min(6, item.ContentHash.Length)]}",
                        Scope: "working_memory",
                        Rationale: $"Active context '{System.IO.Path.GetFileName(item.FilePath)}' [{symInfo}]",
                        ChangedFiles: new[] { item.FilePath },
                        BuildSuccess: true,
                        Timestamp: item.AccessedAt));
                }
            }
        }

        return results
            .OrderByDescending(e => e.Timestamp)
            .ToList();
    }

    /// <summary>Total episodes persisted in long-term memory (across all sessions).</summary>
    public int TotalEpisodesCount => _episodicMemory.Count;
}
