using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Persistence;

namespace CodexEngine.Learning;

/// <summary>
/// Posterior belief distribution result produced by Online Bayesian Revision.
/// </summary>
public record BayesianBeliefResult(
    string DeveloperStyle,
    double PriorProbability,
    double Likelihood,
    double PosteriorProbability,
    string Rationale
);

/// <summary>
/// Online Bayesian Belief Revision Engine updating P(dev_style | obs) = P(obs | dev_style) * P(dev_style) / P(obs).
/// Posterior beliefs are fully persisted to SQLite — the developer's style model accumulates indefinitely across restarts.
/// Design rationale: Continuously updates developer belief model upon each new code observation without discarding history.
/// </summary>
public class BayesianBeliefRevisionEngine
{
    private readonly ConcurrentDictionary<string, (double Posterior, int ObsCount)>
        _beliefs = new(StringComparer.OrdinalIgnoreCase);

    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;
    private readonly object _beliefLock = new();

    public BayesianBeliefRevisionEngine(WriteBatcher? writeBatcher = null, Database? database = null)
    {
        _writeBatcher = writeBatcher;
        _database = database;

        // Seed with uninformative priors (0.50) — will be overridden by DB on load
        _beliefs["prefers_record_types"] = (0.50, 0);
        _beliefs["prefers_async_await"]  = (0.50, 0);
        _beliefs["strict_nulls"]         = (0.50, 0);
        _beliefs["type_hints"]           = (0.50, 0);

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
            cmd.CommandText = "SELECT proposition, posterior, observation_count FROM bayesian_beliefs;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string prop    = reader.GetString(0);
                double post    = reader.GetDouble(1);
                int    obsCount = reader.GetInt32(2);
                _beliefs[prop] = (post, obsCount);
            }
        }
        catch { /* tolerate missing table */ }
    }

    // ── Revise ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Revises posterior belief P(style | obs) given a new observed code event using Bayes' rule.
    /// Formula: P(style | obs) = P(obs | style) * P(style) / P(obs)
    /// Persists updated posterior to SQLite via WriteBatcher.
    /// </summary>
    public BayesianBeliefResult ReviseBelief(
        string developerStyle,
        bool matchesObservation,
        double likelihoodGivenMatch = 0.85,
        double likelihoodGivenMismatch = 0.15)
    {
        double pMatch = Math.Clamp(likelihoodGivenMatch, 1e-6, 1.0 - 1e-6);
        double pMismatch = Math.Clamp(likelihoodGivenMismatch, 1e-6, 1.0 - 1e-6);

        double likelihood = matchesObservation ? pMatch : (1.0 - pMatch);
        double pObsGivenNotStyle = matchesObservation ? pMismatch : (1.0 - pMismatch);

        double prior;
        double posterior;
        int newObsCount;

        lock (_beliefLock)
        {
            var entry = _beliefs.GetValueOrDefault(developerStyle, (0.50, 0));
            prior = entry.Item1;
            double pObs = (likelihood * prior) + (pObsGivenNotStyle * (1.0 - prior));
            posterior = pObs > 0.0 ? Math.Clamp((likelihood * prior) / pObs, 0.01, 0.99) : prior;
            newObsCount = entry.Item2 + 1;
            _beliefs[developerStyle] = (posterior, newObsCount);
        }

        // Persist updated belief to SQLite
        _writeBatcher?.Enqueue(new UpsertBayesianBeliefOp(
            developerStyle,
            posterior,
            newObsCount,
            DateTime.UtcNow
        ));

        string rationale = $"""
            Bayesian Belief Revision for '{developerStyle}':
            * Prior P(Style): {prior:P0}
            * Likelihood P(Obs|Style): {likelihood:P0}
            * Updated Posterior P(Style|Obs): {posterior:P0}
            * Total observations: {newObsCount}
            """;

        return new BayesianBeliefResult(developerStyle, prior, likelihood, posterior, rationale);
    }

    /// <summary>Returns a snapshot of all current belief posteriors.</summary>
    public IReadOnlyDictionary<string, double> GetAllBeliefs()
        => _beliefs.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Item1, StringComparer.OrdinalIgnoreCase);

    /// <summary>Total unique style propositions tracked.</summary>
    public int TotalBeliefsCount => _beliefs.Count;
}
