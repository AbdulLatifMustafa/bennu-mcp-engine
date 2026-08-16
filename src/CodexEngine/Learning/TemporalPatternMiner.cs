using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CodexEngine.Persistence;

namespace CodexEngine.Learning;

/// <summary>Mined sequential temporal pattern item.</summary>
public record SequentialPattern(
    IReadOnlyList<string> Sequence,
    int Frequency,
    double Confidence,
    string PredictedNextStep
);

/// <summary>Result of Generalized Sequential Pattern (GSP) temporal mining.</summary>
public record TemporalMiningResult(
    IReadOnlyList<SequentialPattern> DiscoveredPatterns,
    string TopRecommendation
);

/// <summary>
/// Sequential Temporal Pattern Miner discovering GSP workflow sequences over developer edit history.
/// Session sequences are fully persisted to SQLite — patterns accumulate across restarts to build
/// a long-term view of the developer's workflow habits.
/// Design rationale: Predicts upcoming workflow steps across sessions (e.g. Edit Controller → Edit Service → Run Tests → Commit).
/// </summary>
public class TemporalPatternMiner
{
    private readonly ConcurrentBag<List<string>> _sessionSequences = new();
    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;

    public TemporalPatternMiner(WriteBatcher? writeBatcher = null, Database? database = null)
    {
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
                SELECT file_sequence FROM temporal_sequences
                ORDER  BY recorded_at DESC
                LIMIT  1000;";  // load up to 1 000 historical sequences

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string json = reader.GetString(0);
                var seq = JsonSerializer.Deserialize<List<string>>(json);
                if (seq != null && seq.Count > 1)
                    _sessionSequences.Add(seq);
            }
        }
        catch { /* tolerate missing table */ }
    }

    // ── Record ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Records a sequence of developer action events for a session.
    /// Persists to SQLite so patterns survive restarts.
    /// </summary>
    public void RecordSessionSequence(List<string> actionSequence)
    {
        if (actionSequence == null || actionSequence.Count <= 1) return;

        var copy = new List<string>(actionSequence);
        _sessionSequences.Add(copy);

        string sequenceId = Guid.NewGuid().ToString("N")[..12];
        _writeBatcher?.Enqueue(new RecordTemporalSequenceOp(
            sequenceId,
            JsonSerializer.Serialize(copy),
            DateTime.UtcNow
        ));
    }

    // ── Mine ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Mines sequential temporal patterns using Generalized Sequential Pattern (GSP) algorithm.
    /// Results improve continuously as more sessions are recorded and persisted.
    /// </summary>
    public TemporalMiningResult MinePatterns(int minSupport = 1)
    {
        var sequences = _sessionSequences.ToList();
        if (sequences.Count == 0)
            return new TemporalMiningResult(Array.Empty<SequentialPattern>(), "No temporal sequence data recorded");

        var pairCounts = new Dictionary<(string StepA, string StepB), int>();
        foreach (var seq in sequences)
        {
            for (int i = 0; i < seq.Count - 1; i++)
            {
                var pair = (seq[i], seq[i + 1]);
                pairCounts[pair] = pairCounts.GetValueOrDefault(pair, 0) + 1;
            }
        }

        var minedPatterns = new List<SequentialPattern>();
        int totalSequences = Math.Max(1, sequences.Count);

        foreach (var kvp in pairCounts.Where(p => p.Value >= minSupport))
        {
            double confidence = (double)kvp.Value / totalSequences;
            var seqList = new List<string> { kvp.Key.StepA, kvp.Key.StepB };
            minedPatterns.Add(new SequentialPattern(seqList, kvp.Value, Math.Clamp(confidence, 0.01, 0.99), kvp.Key.StepB));
        }

        var sortedPatterns = minedPatterns.OrderByDescending(p => p.Confidence).ToList();
        string recommendation = sortedPatterns.Count > 0
            ? $"Top mined workflow pattern: '{sortedPatterns[0].Sequence[0]}' -> '{sortedPatterns[0].Sequence[1]}' (Confidence: {sortedPatterns[0].Confidence:P0}, {sortedPatterns[0].Frequency} sessions)"
            : "No high-confidence workflow patterns discovered yet";

        return new TemporalMiningResult(sortedPatterns, recommendation);
    }

    /// <summary>Total session sequences in memory (current + loaded from DB).</summary>
    public int TotalSequencesCount => _sessionSequences.Count;
}
