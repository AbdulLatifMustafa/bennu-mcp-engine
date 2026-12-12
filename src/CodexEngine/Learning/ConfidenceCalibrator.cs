using System;
using System.Collections.Concurrent;
using System.Linq;
using CodexEngine.Parser;

namespace CodexEngine.Learning;

/// <summary>
/// Thread-safe confidence calibration across languages using semantic symbol density,
/// reference resolution rate, and call graph density.
/// </summary>
public static class ConfidenceCalibrator
{
    private static readonly ConcurrentDictionary<string, double> _languageBaselines = new(StringComparer.OrdinalIgnoreCase);

    public static double Calibrate(SemanticEnrichment se, string languageId, int totalLoc)
    {
        double baseline = GetBaseline(languageId);
        double symbolDensity = totalLoc > 0 ? Math.Min((double)se.TotalNamedSymbols / totalLoc * 10, 1.0) : 0.0;
        double resolvedRatio = se.References.Count > 0
            ? (double)se.References.Count(r => r.ResolvedDeclarationName != null) / se.References.Count
            : 0.0;
        double callRatio = se.Declarations.Count > 0
            ? Math.Min((double)se.CallEdges.Count / se.Declarations.Count, 1.0)
            : 0.0;

        double score = 0.25 * baseline + 0.25 * symbolDensity + 0.30 * resolvedRatio + 0.20 * callRatio;
        return Math.Clamp(score, 0.0, 1.0);
    }

    private static double GetBaseline(string languageId)
    {
        string key = languageId ?? string.Empty;
        return _languageBaselines.GetOrAdd(key, static lang => lang.ToLowerInvariant() switch
        {
            "python" => 0.85, "javascript" => 0.82, "typescript" => 0.84,
            "rust" => 0.80, "go" => 0.78, "java" => 0.76,
            "csharp" => 0.88, "cpp" => 0.72, "c" => 0.70,
            "swift" => 0.74, "kotlin" => 0.75, "ruby" => 0.72,
            "php" => 0.70, "scala" => 0.73, "dart" => 0.71,
            "zig" => 0.68, "nim" => 0.66, "haskell" => 0.65,
            _ => 0.60
        });
    }

    public static void UpdateBaseline(string languageId, double observedConfidence)
    {
        string key = languageId ?? string.Empty;
        double safeObserved = double.IsFinite(observedConfidence) ? Math.Clamp(observedConfidence, 0.0, 1.0) : 0.60;
        _languageBaselines.AddOrUpdate(
            key,
            safeObserved,
            (_, current) => Math.Clamp(0.9 * current + 0.1 * safeObserved, 0.0, 1.0));
    }
}
