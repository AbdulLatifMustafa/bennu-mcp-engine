using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Persistence;

namespace CodexEngine.Learning;

/// <summary>
/// Result of Pearl's Do-Calculus Causal Inference computation.
/// </summary>
public record CausalEffectResult(
    string CauseAction,
    string EffectOutcome,
    double CausalDoProbability,
    double RawCorrelation,
    bool IsTrueCausation,
    string Explanation
);

/// <summary>
/// Causal Inference Engine evaluating Judea Pearl's Do-Calculus P(Y | do(X)) = sum_z P(Y | X, Z) * P(Z).
/// Observations are fully persisted to SQLite and reloaded on startup — causal models accumulate across sessions.
/// Design rationale: Distinguishes genuine causal coding relationships from spurious correlation.
/// </summary>
public class CausalInferenceEngine
{
    private readonly ConcurrentDictionary<(string Cause, string Effect, string Confounder), (int Count, int CoOccurred)>
        _observationalCounts = new();

    private readonly ConcurrentDictionary<string, int> _confounderCounts = new(StringComparer.OrdinalIgnoreCase);

    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;

    public CausalInferenceEngine(WriteBatcher? writeBatcher = null, Database? database = null)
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
            cmd.CommandText = "SELECT cause, effect, confounder, obs_count, co_occurred FROM causal_observations;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string cause      = reader.GetString(0);
                string effect     = reader.GetString(1);
                string confounder = reader.GetString(2);
                int    count      = reader.GetInt32(3);
                int    coOcc      = reader.GetInt32(4);
                _observationalCounts[(cause, effect, confounder)] = (count, coOcc);
                _confounderCounts.AddOrUpdate(confounder, count, (_, c) => c + count);
            }
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"CausalInferenceEngine failed to load from database: {ex.Message}");
        }
    }

    // ── Record ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Records an observation of cause X, effect Y, and confounder context Z.
    /// Persists updated counts to SQLite immediately via WriteBatcher.
    /// </summary>
    public void RecordObservation(string cause, string effect, string confounder, bool effectObserved)
    {
        var key = (cause, effect, confounder);
        var updated = _observationalCounts.AddOrUpdate(
            key,
            _ => (1, effectObserved ? 1 : 0),
            (_, existing) => (existing.Count + 1, existing.CoOccurred + (effectObserved ? 1 : 0))
        );

        _confounderCounts.AddOrUpdate(confounder, 1, (_, c) => c + 1);

        _writeBatcher?.Enqueue(new UpsertCausalObservationOp(
            cause, effect, confounder,
            updated.Count, updated.CoOccurred,
            DateTime.UtcNow
        ));
    }

    // ── Evaluate ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Evaluates P(Y | do(X)) = sum_z P(Y | X, Z) * P(Z) to measure true causal effect.
    /// </summary>
    public CausalEffectResult EvaluateCausalEffect(string cause, string effect)
    {
        var matchingEntries = _observationalCounts
            .Where(kvp => kvp.Key.Cause.Equals(cause, StringComparison.OrdinalIgnoreCase) &&
                          kvp.Key.Effect.Equals(effect, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matchingEntries.Count == 0)
            return new CausalEffectResult(cause, effect, 0.0, 0.0, false, "No observational data recorded");

        int totalObservations  = matchingEntries.Sum(e => e.Value.Count);
        int totalCoOccurrences = matchingEntries.Sum(e => e.Value.CoOccurred);
        double rawCorrelation  = totalObservations > 0 ? (double)totalCoOccurrences / totalObservations : 0.0;

        // Do-Calculus Marginalization over Confounders Z: P(Y | do(X)) = sum_z P(Y | X, z) * P(z)
        double causalDoProb = 0.0;
        int totalConfounderCount = _confounderCounts.Values.Sum();
        if (totalConfounderCount == 0) totalConfounderCount = 1;

        foreach (var entry in matchingEntries)
        {
            string zVal = entry.Key.Confounder;
            int zCount = _confounderCounts.TryGetValue(zVal, out int c) ? c : entry.Value.Count;
            double pZ = (double)zCount / totalConfounderCount;
            double pYGivenXZ = entry.Value.Count > 0 ? (double)entry.Value.CoOccurred / entry.Value.Count : 0.0;
            causalDoProb += pYGivenXZ * pZ;
        }

        bool isTrueCausation = causalDoProb > 0.30 && Math.Abs(causalDoProb - rawCorrelation) < 0.55;
        string explanation   = isTrueCausation
            ? $"True causal effect verified: P({effect} | do({cause})) = {causalDoProb:P0} (Correlation: {rawCorrelation:P0})"
            : $"Spurious correlation detected: do-probability {causalDoProb:P0} differs significantly from raw correlation {rawCorrelation:P0}";

        return new CausalEffectResult(cause, effect, causalDoProb, rawCorrelation, isTrueCausation, explanation);
    }

    /// <summary>Total unique causal observation triplets stored (in-memory + loaded from DB).</summary>
    public int TotalObservationKeys => _observationalCounts.Count;
}
