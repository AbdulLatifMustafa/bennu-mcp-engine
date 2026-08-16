using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Result of Self-Supervised Contrastive Learning loss evaluation.
/// </summary>
public record ContrastiveLossResult(
    double InfoNceLoss,
    double PositiveSimilarity,
    double NegativeSimilarity,
    bool IsRewardAssigned,
    string Rationale
);

/// <summary>
/// Self-Supervised Contrastive Learning Engine evaluating InfoNCE Loss: L_contrastive = -log(exp(sim(z_i, z_pos)/tau) / sum(exp(sim(z_i, z_k)/tau))).
/// Design rationale: Rewards valid passing build pairs (positives) and penalizes failing code pairs (negatives) without manual labels.
/// </summary>
public class ContrastiveLearningEngine
{
    private readonly double _temperature;

    public ContrastiveLearningEngine(double temperature = 0.50)
    {
        _temperature = Math.Max(0.10, temperature);
    }

    /// <summary>
    /// Computes InfoNCE Loss over positive (passing build) and negative (failing build) code pair embeddings.
    /// </summary>
    public ContrastiveLossResult EvaluateContrastiveLoss(double[] anchorVec, double[] posVec, IReadOnlyList<double[]> negVecs)
    {
        if (anchorVec == null || posVec == null || negVecs == null || negVecs.Count == 0)
        {
            return new ContrastiveLossResult(0.0, 0.0, 0.0, false, "Insufficient contrastive vectors");
        }

        double posSim = CosineSim(anchorVec, posVec);
        var negSims = negVecs.Select(n => CosineSim(anchorVec, n)).ToList();

        double expPos = Math.Exp(posSim / _temperature);
        double expSumNeg = negSims.Sum(ns => Math.Exp(ns / _temperature));
        double denom = expPos + expSumNeg;

        // InfoNCE Loss Formula
        double loss = -Math.Log(expPos / Math.Max(1e-9, denom));
        double avgNegSim = negSims.Average();

        bool isReward = posSim > avgNegSim;
        string rationale = $"""
            Contrastive InfoNCE Evaluation:
            * InfoNCE Loss: {loss:F4}
            * Positive Pair Similarity: {posSim:P0}
            * Average Negative Similarity: {avgNegSim:P0}
            * Reward Status: {(isReward ? "Rewarded ✅" : "Penalized ❌")}
            """;

        return new ContrastiveLossResult(loss, posSim, avgNegSim, isReward, rationale);
    }

    private static double CosineSim(double[] a, double[] b)
    {
        if (a.Length != b.Length) return 0.0;
        double dot = 0.0, nA = 0.0, nB = 0.0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            nA += a[i] * a[i];
            nB += b[i] * b[i];
        }
        if (nA <= 0.0 || nB <= 0.0) return 0.0;
        return dot / (Math.Sqrt(nA) * Math.Sqrt(nB));
    }
}
