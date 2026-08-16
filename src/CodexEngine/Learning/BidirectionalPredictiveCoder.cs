using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Result of bidirectional predictive coding evaluation.
/// </summary>
public record PredictiveCodingResult(
    string PredictedToken,
    string ActualToken,
    double PredictionError,
    double UpdatedConfidence,
    string UpdateLog
);

/// <summary>
/// Bidirectional Predictive Coder implementing Top-Down prediction and Bottom-Up error correction theta <- theta + eta * delta_error.
/// Design rationale: Predicts upcoming code tokens top-down while correcting predictive error bottom-up.
/// </summary>
public class BidirectionalPredictiveCoder
{
    private double _modelConfidence = 0.50;
    private readonly double _learningRate;

    public BidirectionalPredictiveCoder(double learningRate = 0.10)
    {
        _learningRate = Math.Clamp(learningRate, 0.01, 0.50);
    }

    /// <summary>
    /// Predicts upcoming token and updates predictive model parameters using bottom-up error correction.
    /// Formula: PredictionError = Actual - Predicted, theta <- theta + eta * delta_error
    /// </summary>
    public PredictiveCodingResult ProcessTokenPrediction(string contextSnippet, string actualToken)
    {
        if (string.IsNullOrWhiteSpace(contextSnippet) || string.IsNullOrWhiteSpace(actualToken))
        {
            return new PredictiveCodingResult("unknown", "unknown", 1.0, _modelConfidence, "Empty context or actual token");
        }

        // Top-Down Prediction
        string predictedToken = TopDownPredict(contextSnippet);

        // Bottom-Up Error Correction
        bool isMatch = predictedToken.Equals(actualToken, StringComparison.OrdinalIgnoreCase);
        double predictionError = isMatch ? 0.0 : 1.0;

        double deltaError = isMatch ? (1.0 - _modelConfidence) : (0.0 - _modelConfidence);
        _modelConfidence = Math.Clamp(_modelConfidence + (_learningRate * deltaError), 0.05, 0.99);

        string updateLog = $"""
            Predictive Coding Update:
            * Top-Down Predicted: '{predictedToken}'
            * Bottom-Up Actual: '{actualToken}'
            * Prediction Error: {predictionError:F2}
            * Model Confidence updated to: {_modelConfidence:P0}
            """;

        return new PredictiveCodingResult(predictedToken, actualToken, predictionError, _modelConfidence, updateLog);
    }

    private static string TopDownPredict(string contextSnippet)
    {
        if (contextSnippet.Contains("public class")) return "record";
        if (contextSnippet.Contains("async")) return "await";
        if (contextSnippet.Contains("try")) return "catch";
        if (contextSnippet.Contains("using")) return "var";
        return "void";
    }
}
