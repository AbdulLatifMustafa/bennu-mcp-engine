using System.Collections.Concurrent;
using CodexEngine.Core;
using CodexEngine.Persistence;
using Microsoft.Data.Sqlite;

namespace CodexEngine.Learning;

/// <summary>
/// Singleton service managing developer tendency profiles with in-memory caching and lazy temporal decay.
///
/// Cold-Start Enhancement:
///   When a new (dimension, scope) pair is observed for the first time, the store computes
///   a global community prior μ from all other scopes that already have data for that dimension.
///   The new tendency is seeded via BetaTendency.FromGlobalPrior(μ, kappa=10) instead of
///   blind Beta(1,1). This halves the real observations needed to cross the Confidence>=20 threshold.
///
/// Design rationale: Filtering observations with Confidence >= 20 eliminates statistical noise
/// and ensures stable recommendations.
/// </summary>
public class TendencyStore
{
    private readonly WriteBatcher _writeBatcher;
    private readonly Database? _database;
    private readonly AdaptiveErrorBudget? _errorBudget;
    private readonly Mcp.ServerContext? _serverContext;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, (BetaTendency Tendency, DateTime LastSeen)>> _store = new(StringComparer.OrdinalIgnoreCase);

    // ── Global Prior Configuration ─────────────────────────────────────────────────
    // kappa = number of pseudo-observations contributed by the global community prior.
    // Recommended 8–12: gives meaningful head-start without drowning real observations.
    private const double GlobalPriorKappa = 10.0;

    public TendencyStore(
        WriteBatcher writeBatcher,
        Database? database = null,
        AdaptiveErrorBudget? errorBudget = null,
        Mcp.ServerContext? serverContext = null)
    {
        _writeBatcher = writeBatcher ?? throw new ArgumentNullException(nameof(writeBatcher));
        _database = database;
        _errorBudget = errorBudget;
        _serverContext = serverContext;
        LoadFromDatabase();
    }

    private void LoadFromDatabase()
    {
        if (_database == null) return;

        try
        {
            using var connection = _database.CreateConnection();
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT scope, dimension, alpha, beta, last_seen FROM tendencies;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                string scope = reader.GetString(0);
                string dimension = reader.GetString(1);
                double alpha = reader.GetDouble(2);
                double beta = reader.GetDouble(3);
                DateTime lastSeen = DateTime.TryParse(reader.GetString(4), out var dt) ? dt : DateTime.UtcNow;

                var scopeDict = _store.GetOrAdd(scope, _ => new ConcurrentDictionary<string, (BetaTendency, DateTime)>(StringComparer.OrdinalIgnoreCase));
                scopeDict[dimension] = (new BetaTendency(alpha, beta), lastSeen);
            }
        }
        catch (Exception ex)
        {
            _errorBudget?.RecordFailure("TendencyStore", ex);
        }
    }

    /// <summary>
    /// Records a developer choice observation for a given scope and dimension.
    /// On first observation for a new (scope, dimension), seeds the tendency from
    /// the global community prior (Hierarchical Bayesian Cold-Start mitigation).
    /// </summary>
    public void Observe(string scope, string dimension, bool accepted)
        => RecordObservation(scope, dimension, accepted, 1.0);

    /// <summary>
    /// Records an explicit developer or AI assistant directive with stronger Bayesian pseudo-count weight
    /// so user-stated preferences immediately graduate past the Confidence >= 20 noise gate.
    /// </summary>
    public void ObserveExplicitDirective(string scope, string dimension, bool accepted, double explicitWeight = 18.0)
        => RecordObservation(scope, dimension, accepted, Math.Max(1.0, explicitWeight));

    private void RecordObservation(string scope, string dimension, bool accepted, double weight)
    {
        if (string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(dimension)) return;

        var scopeDict = _store.GetOrAdd(scope, _ => new ConcurrentDictionary<string, (BetaTendency, DateTime)>(StringComparer.OrdinalIgnoreCase));
        var now = DateTime.UtcNow;

        var entry = scopeDict.AddOrUpdate(
            dimension,
            // ── NEW tendency: seed from global community prior ──────────────────
            _ =>
            {
                var t = BuildSeedTendency(dimension, scope);
                t.Observe(accepted, weight);
                return (t, now);
            },
            // ── EXISTING tendency: Bayesian update with explicit or passive weight ─
            (_, existing) =>
            {
                existing.Tendency.Observe(accepted, weight);
                return (existing.Tendency, now);
            });

        _writeBatcher.Enqueue(new UpsertTendencyOp(
            scope,
            dimension,
            entry.Tendency.Alpha,
            entry.Tendency.Beta,
            now
        ));

        // Proactively notify MCP of updated tendencies
        _ = _serverContext?.NotifyResourceChangedAsync("tendencies://project");
    }

    /// <summary>
    /// Computes a new seed tendency for a (scope, dimension) that has no prior observations.
    ///
    /// Algorithm (Hierarchical Bayesian Prior Transfer):
    ///   1. Gather all OTHER scopes that already have Confidence >= 20 for this dimension.
    ///   2. Compute their weighted mean probability μ = Σ(alpha_i) / Σ(alpha_i + beta_i).
    ///   3. If μ is available, seed via BetaTendency.FromGlobalPrior(μ, kappa=10).
    ///   4. Otherwise fall back to standard Beta(1,1).
    /// </summary>
    private BetaTendency BuildSeedTendency(string dimension, string newScope)
    {
        double totalAlpha = 0.0;
        double totalBeta  = 0.0;
        int    contributors = 0;

        foreach (var (existingScope, scopeDict) in _store)
        {
            if (existingScope.Equals(newScope, StringComparison.OrdinalIgnoreCase)) continue;
            if (!scopeDict.TryGetValue(dimension, out var entry)) continue;
            if (entry.Tendency.Confidence < 20.0) continue;  // only warm data informs the prior

            totalAlpha += entry.Tendency.Alpha;
            totalBeta  += entry.Tendency.Beta;
            contributors++;
        }

        if (contributors == 0 || (totalAlpha + totalBeta) < 1.0)
        {
            // No community data yet — plain Beta(1,1), identical to original behaviour
            return new BetaTendency();
        }

        double globalMean = totalAlpha / (totalAlpha + totalBeta);
        Core.EngineLogStream.Log(
            $"[ColdStart] Seeding '{dimension}' for new scope from {contributors} contributor(s): " +
            $"μ={globalMean:F3} κ={GlobalPriorKappa} → Confidence={GlobalPriorKappa:F0} (saves {GlobalPriorKappa:F0} observations)");

        return BetaTendency.FromGlobalPrior(globalMean, GlobalPriorKappa);
    }

    /// <summary>
    /// Returns the tendency profile for a scope, strictly filtering Confidence < 20 as statistical noise.
    /// Design rationale: Strict noise gate filtering at Confidence < 20 prevents exposing unverified or noisy preferences to AI models.
    /// </summary>
    public Dictionary<string, double> GetTendencyProfile(string scope)
    {
        var result = new Dictionary<string, double>();
        if (string.IsNullOrWhiteSpace(scope) || !_store.TryGetValue(scope, out var scopeDict))
        {
            return result;
        }

        foreach (var (dimension, (tendency, lastSeen)) in scopeDict)
        {
            if (tendency.Confidence < 20.0)
            {
                // Statistical noise - do not expose
                continue;
            }

            double effectiveProb = DecayCalculator.EffectiveProbability(tendency.Alpha, tendency.Beta, lastSeen);
            result[dimension] = effectiveProb;
        }

        return result;
    }

    /// <summary>
    /// Returns raw tendency for testing and inspection.
    /// </summary>
    public BetaTendency? GetRawTendency(string scope, string dimension)
    {
        if (_store.TryGetValue(scope, out var scopeDict) && scopeDict.TryGetValue(dimension, out var entry))
        {
            return entry.Tendency;
        }
        return null;
    }

    /// <summary>
    /// Returns a diagnostic warmth summary for a scope:
    /// how many dimensions are warm (Confidence >= 20) vs still warming up.
    /// Exposed to MCP tools for transparency to the AI model.
    /// </summary>
    public (int Warm, int WarmingUp, int PrimedFromGlobal, double AverageObservationsToWarm) GetWarmthStatus(string scope)
    {
        if (!_store.TryGetValue(scope, out var scopeDict))
            return (0, 0, 0, 0.0);

        int warm = 0, warming = 0, primed = 0;
        double totalToWarm = 0.0;

        foreach (var (_, (tendency, _)) in scopeDict)
        {
            if (tendency.IsWarm)
                warm++;
            else
            {
                warming++;
                totalToWarm += tendency.ObservationsToWarm;
                if (tendency.SeedFromGlobalPrior) primed++;
            }
        }

        double avgToWarm = warming > 0 ? totalToWarm / warming : 0.0;
        return (warm, warming, primed, avgToWarm);
    }
}
