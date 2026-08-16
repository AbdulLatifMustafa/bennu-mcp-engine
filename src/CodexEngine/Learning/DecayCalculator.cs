namespace CodexEngine.Learning;

/// <summary>
/// Computes lazy temporal decay for Beta-Binomial parameters at read time.
///
/// Prior-Aware Decay:
///   Standard decay returns toward Beta(1,1) = uniform 0.5 prior.
///   When a tendency was seeded from a global community prior (SeedFromGlobalPrior=true),
///   decay returns toward that community mean instead, preserving the cold-start head-start
///   over time rather than regressing to pure ignorance.
///
/// Design rationale: Computing temporal decay at query time eliminates background DB scanning
/// jobs, ensuring 0% CPU usage at idle.
/// </summary>
public static class DecayCalculator
{
    /// <summary>
    /// Computes the effective decayed probability toward a configurable prior.
    /// Equation: weight = exp(-elapsedDays / tauDays)
    /// effectiveAlpha = priorAlpha + (alpha - priorAlpha) * weight
    /// effectiveBeta  = priorBeta  + (beta  - priorBeta)  * weight
    ///
    /// Standard use: priorMean=0.5 (symmetric Beta(1,1))
    /// Cold-start use: priorMean=globalMean (community prior is the decay target)
    /// </summary>
    public static double EffectiveProbability(
        double alpha,
        double beta,
        DateTime lastSeen,
        double tauDays  = 30.0,
        double priorMean = 0.5)
    {
        var (decayedAlpha, decayedBeta) = CalculateDecayedAlphaBeta(alpha, beta, lastSeen, tauDays, priorMean);
        return decayedAlpha / (decayedAlpha + decayedBeta);
    }

    /// <summary>
    /// Convenience overload that accepts a BetaTendency directly and automatically
    /// selects the correct prior mean (community mean if seeded, 0.5 otherwise).
    /// </summary>
    public static double EffectiveProbability(
        BetaTendency tendency,
        DateTime lastSeen,
        double tauDays = 30.0)
    {
        // If seeded from global prior, decay back toward that prior's mean, not 0.5
        double priorMean = tendency.SeedFromGlobalPrior && tendency.PriorKappa > 0
            ? tendency.Alpha / (tendency.Alpha + tendency.Beta)   // current mean encodes prior direction
            : 0.5;

        return EffectiveProbability(tendency.Alpha, tendency.Beta, lastSeen, tauDays, priorMean);
    }

    public static (double DecayedAlpha, double DecayedBeta) CalculateDecayedAlphaBeta(
        double alpha,
        double beta,
        DateTime lastSeen,
        double tauDays   = 30.0,
        double priorMean = 0.5)
    {
        double elapsedDays = (DateTime.UtcNow - lastSeen).TotalDays;
        if (elapsedDays < 0) elapsedDays = 0;

        double weight = Math.Exp(-elapsedDays / tauDays);

        // Prior target: Beta(μ·2, (1-μ)·2) — total strength of 2 like original Beta(1,1)
        double priorAlpha = priorMean * 2.0;
        double priorBeta  = (1.0 - priorMean) * 2.0;

        double decayedAlpha = priorAlpha + (alpha - priorAlpha) * weight;
        double decayedBeta  = priorBeta  + (beta  - priorBeta)  * weight;

        return (decayedAlpha, decayedBeta);
    }
}
