using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

public enum CodeIntent
{
    Unknown,
    FeatureAddition,
    BugFix,
    Refactor,
    Performance,
    Security,
    Test,
    Documentation
}

public static class IntentClassifier
{
    public static CodeIntent Classify(
        IReadOnlyList<string> stylePatterns,
        IReadOnlyList<string> securityFindings,
        string fileName)
    {
        if (IsTestFile(fileName)) return CodeIntent.Test;
        if (IsDocFile(fileName)) return CodeIntent.Documentation;

        bool hasSecurity = securityFindings.Count > 0;
        bool hasPattern = stylePatterns.Count > 0;

        if (hasSecurity)
        {
            bool containsFix = stylePatterns.Any(p =>
                p.Contains("SECURITY") || p.Contains("VALIDATION") || p.Contains("SANITIZE"));
            if (containsFix) return CodeIntent.Security;
        }

        bool hasFeaturePatterns = stylePatterns.Any(p =>
            p.Contains("NEW_") || p.Contains("FEATURE_") || p.Contains("ADD_"));
        if (hasFeaturePatterns) return CodeIntent.FeatureAddition;

        bool hasRefactorPatterns = stylePatterns.Any(p =>
            p.Contains("RENAME") || p.Contains("MOVE_") || p.Contains("EXTRACT_") ||
            p.Contains("INLINE_") || p.Contains("SIMPLIFY"));
        if (hasRefactorPatterns) return CodeIntent.Refactor;

        if (hasSecurity) return CodeIntent.Security;

        return hasPattern ? CodeIntent.Refactor : CodeIntent.Unknown;
    }

    private static bool IsTestFile(string fileName)
    {
        string name = fileName.ToLowerInvariant();
        return name.Contains("test") || name.Contains("spec") || name.Contains("_test") ||
               name.Contains("_spec") || name.StartsWith("test") || name.EndsWith("test");
    }

    private static bool IsDocFile(string fileName)
    {
        string ext = System.IO.Path.GetExtension(fileName)?.ToLowerInvariant() ?? "";
        return ext == ".md" || ext == ".txt" || ext == ".rst" || ext == ".adoc";
    }
}
