using System;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Parser;

namespace CodexEngine.Learning;

public static class ConfidenceCalibrator
{
    private static readonly Dictionary<string, double> _languageBaselines = new();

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
        if (_languageBaselines.TryGetValue(languageId, out var bl)) return bl;
        double b = languageId switch
        {
            "python" => 0.85, "javascript" => 0.82, "typescript" => 0.84,
            "rust" => 0.80, "go" => 0.78, "java" => 0.76,
            "csharp" => 0.88, "cpp" => 0.72, "c" => 0.70,
            "swift" => 0.74, "kotlin" => 0.75, "ruby" => 0.72,
            "php" => 0.70, "scala" => 0.73, "dart" => 0.71,
            "zig" => 0.68, "nim" => 0.66, "haskell" => 0.65,
            _ => 0.60
        };
        _languageBaselines[languageId] = b;
        return b;
    }

    public static void UpdateBaseline(string languageId, double observedConfidence)
    {
        if (_languageBaselines.TryGetValue(languageId, out var current))
            _languageBaselines[languageId] = 0.9 * current + 0.1 * observedConfidence;
        else
            _languageBaselines[languageId] = observedConfidence;
    }
}
