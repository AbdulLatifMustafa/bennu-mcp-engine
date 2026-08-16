using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Watcher;

/// <summary>
/// Classified intent category.
/// </summary>
public enum DeveloperIntentCategory
{
    SecurityHardening,
    PerformanceOptimization,
    ReadabilityRefactoring,
    FeatureAddition,
    BugFixing,
    Unknown
}

/// <summary>
/// Result of developer intent classification from staged diff patterns.
/// </summary>
public record IntentRecognitionResult(
    DeveloperIntentCategory PrimaryIntent,
    double Confidence,
    IReadOnlyList<string> SupportingEvidence,
    string IntentSummary
);

/// <summary>
/// Intent Recognizer inferring developer motivation from staged code diff patterns.
/// Design rationale: Classifies whether changes represent Security Hardening, Performance Optimization, Readability Refactoring, or Feature Addition.
/// </summary>
public class IntentRecognizer
{
    /// <summary>
    /// Classifies developer intent from a code diff snippet.
    /// </summary>
    public IntentRecognitionResult ClassifyIntent(string diffContent)
    {
        if (string.IsNullOrWhiteSpace(diffContent))
        {
            return new IntentRecognitionResult(DeveloperIntentCategory.Unknown, 0.0, Array.Empty<string>(), "Empty diff content");
        }

        var evidence = new List<string>();
        double secScore = 0.0;
        double perfScore = 0.0;
        double readScore = 0.0;
        double featScore = 0.0;

        // Security Hardening Indicators
        if (diffContent.Contains("try") || diffContent.Contains("catch") || diffContent.Contains("HtmlEncode") || diffContent.Contains("SqlParameter"))
        {
            secScore += 0.80;
            evidence.Add("Added exception handling / parameter sanitization");
        }

        // Performance Optimization Indicators
        if (diffContent.Contains("async") || diffContent.Contains("await") || diffContent.Contains("Span<") || diffContent.Contains("MemoryCache"))
        {
            perfScore += 0.85;
            evidence.Add("Added non-blocking async execution / memory optimization");
        }

        // Readability Refactoring Indicators
        if (diffContent.Contains("record ") || diffContent.Contains("var ") || diffContent.Contains("nameof("))
        {
            readScore += 0.75;
            evidence.Add("Converted classes to records / modern C# syntax");
        }

        // Feature Addition Indicators
        if (diffContent.Contains("public class") || diffContent.Contains("public interface") || diffContent.Contains("public void"))
        {
            featScore += 0.65;
            evidence.Add("Declared new class, interface, or method API contract");
        }

        var scores = new List<(DeveloperIntentCategory Intent, double Score)>
        {
            (DeveloperIntentCategory.SecurityHardening, secScore),
            (DeveloperIntentCategory.PerformanceOptimization, perfScore),
            (DeveloperIntentCategory.ReadabilityRefactoring, readScore),
            (DeveloperIntentCategory.FeatureAddition, featScore)
        };

        var best = scores.OrderByDescending(s => s.Score).First();
        double maxScore = Math.Max(0.10, best.Score);
        double confidence = Math.Clamp(maxScore / (scores.Sum(s => s.Score) + 0.10), 0.30, 0.95);

        DeveloperIntentCategory category = maxScore > 0.30 ? best.Intent : DeveloperIntentCategory.Unknown;
        string summary = $"Recognized Intent: [{category}] with {confidence:P0} confidence";

        return new IntentRecognitionResult(category, confidence, evidence, summary);
    }
}
