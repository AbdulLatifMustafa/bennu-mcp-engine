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
    private readonly Random _random = new();

    /// <summary>
    /// Samples theta ~ Beta(alpha, beta) using Gamma variate transformation.
    /// </summary>
    public double SampleBeta(double alpha, double beta)
    {
        double u = SampleGamma(alpha, 1.0);
        double v = SampleGamma(beta, 1.0);

        if (u + v <= 0.0) return 0.5;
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

        var sampled = new List<(string Dimension, double Sample, double Alpha, double Beta)>();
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

    private double SampleGamma(double shape, double scale)
    {
        // Marsaglia and Tsang method for Gamma random variates
        if (shape < 1.0)
        {
            return SampleGamma(1.0 + shape, scale) * Math.Pow(_random.NextDouble(), 1.0 / shape);
        }

        double d = shape - 1.0 / 3.0;
        double c = 1.0 / Math.Sqrt(9.0 * d);

        while (true)
        {
            double z = SampleStandardNormal();
            double v = 1.0 + c * z;
            if (v <= 0.0) continue;

            v = v * v * v;
            double u = _random.NextDouble();

            if (u < 1.0 - 0.0331 * z * z * z * z) return d * v * scale;
            if (Math.Log(u) < 0.5 * z * z + d * (1.0 - v + Math.Log(v))) return d * v * scale;
        }
    }

    private double SampleStandardNormal()
    {
        // Box-Muller transformation
        double u1 = 1.0 - _random.NextDouble();
        double u2 = 1.0 - _random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }
}
