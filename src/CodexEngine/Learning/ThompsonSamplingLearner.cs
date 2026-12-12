using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Active sampling result produced via Thompson Sampling.
/// </summary>
public record ThompsonSamplingResult(
    string SelectedDimension,
    double SampledProbability,
    double Confidence,
    string Rationale
);

/// <summary>
/// Thompson Sampling Preference Learner using Bayesian Multi-Armed Bandit (Beta-Binomial Conjugate Model).
/// Design rationale: Samples theta_k ~ Beta(alpha_k, beta_k) using Gamma variate generation to balance Exploration vs Exploitation for developer coding preferences.
/// </summary>
public class ThompsonSamplingLearner
{
    /// <summary>
    /// Samples theta ~ Beta(alpha, beta) using Gamma variate transformation.
    /// </summary>
    public double SampleBeta(double alpha, double beta)
    {
        double safeAlpha = double.IsFinite(alpha) ? Math.Clamp(alpha, 1e-3, 1e6) : 1.0;
        double safeBeta = double.IsFinite(beta) ? Math.Clamp(beta, 1e-3, 1e6) : 1.0;

        double u = SampleGamma(safeAlpha, 1.0);
        double v = SampleGamma(safeBeta, 1.0);

        if (u + v <= 0.0 || !double.IsFinite(u + v)) return safeAlpha / (safeAlpha + safeBeta);
        return Math.Clamp(u / (u + v), 0.0, 1.0);
    }

    /// <summary>
    /// Selects the optimal candidate dimension using Thompson Sampling exploration vs exploitation.
    /// </summary>
    public ThompsonSamplingResult SelectOptimalPreference(IReadOnlyList<(string Dimension, double Alpha, double Beta)> candidates)
    {
        if (candidates == null || candidates.Count == 0)
        {
            return new ThompsonSamplingResult("none", 0.5, 2.0, "No preference candidates provided");
        }

        var sampled = new List<(string Dimension, double Sample, double Alpha, double Beta)>(candidates.Count);
        foreach (var c in candidates)
        {
            double sample = SampleBeta(c.Alpha, c.Beta);
            sampled.Add((c.Dimension, sample, c.Alpha, c.Beta));
        }

        var best = sampled.OrderByDescending(s => s.Sample).First();
        double confidence = best.Alpha + best.Beta;
        string rationale = $"Thompson Sampling selected '{best.Dimension}' with sampled probability {best.Sample:P0} (Alpha={best.Alpha}, Beta={best.Beta})";

        return new ThompsonSamplingResult(best.Dimension, best.Sample, confidence, rationale);
    }

    private static double SampleGamma(double shape, double scale)
    {
        double safeShape = Math.Max(1e-3, shape);
        double safeScale = Math.Max(1e-6, scale);

        // Marsaglia and Tsang method for Gamma random variates (Johnk/boost for shape < 1)
        if (safeShape < 1.0)
        {
            double uUniform = Math.Max(Random.Shared.NextDouble(), 1e-15);
            return SampleGamma(1.0 + safeShape, safeScale) * Math.Pow(uUniform, 1.0 / safeShape);
        }

        double d = safeShape - 1.0 / 3.0;
        double c = 1.0 / Math.Sqrt(9.0 * d);
        const int maxIterations = 10_000;

        for (int iter = 0; iter < maxIterations; iter++)
        {
            double z = SampleStandardNormal();
            double v = 1.0 + c * z;
            if (v <= 0.0) continue;

            v = v * v * v;
            double u = Math.Max(Random.Shared.NextDouble(), 1e-15);

            if (u < 1.0 - 0.0331 * z * z * z * z) return d * v * safeScale;
            if (Math.Log(u) < 0.5 * z * z + d * (1.0 - v + Math.Log(v))) return d * v * safeScale;
        }

        // Mean fallback in degenerate numerical edge cases
        return safeShape * safeScale;
    }

    private static double SampleStandardNormal()
    {
        // Box-Muller transformation over lock-free thread-local Random.Shared
        double u1 = Math.Max(1.0 - Random.Shared.NextDouble(), 1e-15);
        double u2 = Random.Shared.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }
}
