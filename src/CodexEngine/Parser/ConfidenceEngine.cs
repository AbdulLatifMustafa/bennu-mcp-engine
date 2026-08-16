using System;

namespace CodexEngine.Parser;

public class ConfidenceEngine
{
    private static readonly Lazy<ConfidenceEngine> _instance = new(() => new ConfidenceEngine());
    public static ConfidenceEngine Instance => _instance.Value;

    public double CalculateConfidence(
        double authority,
        double completeness,
        double scope,
        double crossFile,
        double depth,
        double consistency)
    {
        return authority * completeness * scope * crossFile * depth * consistency;
    }

    public double DetermineAuthority(string provenance)
    {
        if (provenance.Contains("Roslyn", StringComparison.OrdinalIgnoreCase)) return 1.0;
        if (provenance.Contains("Native", StringComparison.OrdinalIgnoreCase) || provenance.Contains("Tree-sitter", StringComparison.OrdinalIgnoreCase)) return 0.95;
        if (provenance.Contains("Managed", StringComparison.OrdinalIgnoreCase) || provenance.Contains("Lexical", StringComparison.OrdinalIgnoreCase)) return 0.80;
        return 0.30; // Pattern or fallback
    }
}
