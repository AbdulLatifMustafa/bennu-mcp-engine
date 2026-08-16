using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Result of MAML Few-Shot Meta-Learning Adaptation.
/// </summary>
public record MetaAdaptationResult(
    string TaskId,
    double InitialLoss,
    double AdaptedLoss,
    IReadOnlyDictionary<string, double> AdaptedParameters,
    string Summary
);

/// <summary>
/// Two-Loop Few-Shot Parameter Adapter using inner-task error steps (theta') and outer-loop meta updates (theta*).
/// Design rationale: Enables rapid deterministic parameter adaptation to developer coding habits within <= 5 observations.
/// </summary>
public class MetaLearningAdapter
{
    private readonly double _alpha; // Outer loop learning rate
    private readonly double _beta;  // Inner loop learning rate

    public MetaLearningAdapter(double alpha = 0.05, double beta = 0.10)
    {
        _alpha = Math.Clamp(alpha, 0.01, 0.20);
        _beta = Math.Clamp(beta, 0.01, 0.50);
    }

    /// <summary>
    /// Performs MAML inner & outer loop gradient updates over a task dataset of few-shot observations.
    /// </summary>
    public MetaAdaptationResult AdaptFewShot(string taskId, Dictionary<string, double> initialParams, IReadOnlyList<(string Feature, bool Observed)> observations)
    {
        if (initialParams == null || initialParams.Count == 0 || observations == null || observations.Count == 0)
        {
            return new MetaAdaptationResult(taskId, 0.0, 0.0, initialParams ?? new Dictionary<string, double>(), "Empty adaptation dataset");
        }

        double initialLoss = ComputeLoss(initialParams, observations);

        // 1. Inner Loop Adaptation (Task-Specific Parameter Step theta')
        var thetaPrime = new Dictionary<string, double>(initialParams, StringComparer.OrdinalIgnoreCase);
        foreach (var obs in observations)
        {
            double currentVal = thetaPrime.GetValueOrDefault(obs.Feature, 0.50);
            double error = (obs.Observed ? 1.0 : 0.0) - currentVal;
            thetaPrime[obs.Feature] = Math.Clamp(currentVal + (_beta * error), 0.01, 0.99);
        }

        // 2. Outer Loop Meta-Update (Global Parameter Update theta*)
        var thetaStar = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in initialParams)
        {
            double innerVal = thetaPrime.GetValueOrDefault(kvp.Key, kvp.Value);
            double metaGrad = innerVal - kvp.Value;
            thetaStar[kvp.Key] = Math.Clamp(kvp.Value + (_alpha * metaGrad), 0.01, 0.99);
        }

        double adaptedLoss = ComputeLoss(thetaStar, observations);
        string summary = $"MAML adapted taskId '{taskId}' across {observations.Count} few-shot observations: Loss reduced from {initialLoss:F4} to {adaptedLoss:F4}";

        return new MetaAdaptationResult(taskId, initialLoss, adaptedLoss, thetaStar, summary);
    }

    private static double ComputeLoss(Dictionary<string, double> paramsDict, IReadOnlyList<(string Feature, bool Observed)> observations)
    {
        double totalLoss = 0.0;
        foreach (var obs in observations)
        {
            double pred = paramsDict.GetValueOrDefault(obs.Feature, 0.50);
            double target = obs.Observed ? 1.0 : 0.0;
            totalLoss += (target - pred) * (target - pred);
        }
        return totalLoss / Math.Max(1, observations.Count);
    }
}
