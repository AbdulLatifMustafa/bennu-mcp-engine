using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodexEngine.Parser;

public static class UniversalQueryEngine
{
    public static List<string> GenerateStylePatterns(TreeSitterNode root)
    {
        var patterns = new List<string>();
        CollectStylePatterns(root, patterns);
        return patterns;
    }

    public static List<SecurityFinding> GenerateSecurityFindings(
        TreeSitterNode root, string language, string filePath)
    {
        var findings = new List<SecurityFinding>();
        WalkSecurity(root, language, filePath, findings);
        return findings;
    }

    private static void CollectStylePatterns(TreeSitterNode node, List<string> patterns)
    {
        string t = node.Type;
        string txt = node.Text?.Trim() ?? "";

        if (t.Contains("comment"))
        {
            if (txt.StartsWith("//") || txt.StartsWith("#"))
                patterns.Add("LINE_COMMENT");
            else if (txt.StartsWith("/*"))
                patterns.Add("BLOCK_COMMENT");
        }

        if (t.Contains("string") && txt.Contains("${"))
            patterns.Add("INTERPOLATED_STRING");
        if (t.Contains("string") && (txt.Contains("sk-live") || txt.Contains("sk-prod")))
            patterns.Add("SUSPICIOUS_SECRET_PREFIX");
        if (t.Contains("identifier") && txt.StartsWith('_'))
            patterns.Add("UNUSED_PREFIX");
        if (t.Contains("assignment") && txt.Contains("+="))
            patterns.Add("COMPOUND_ASSIGNMENT");

        foreach (var c in node.Children)
            CollectStylePatterns(c, patterns);
    }

    private static void WalkSecurity(
        TreeSitterNode node, string language, string filePath,
        List<SecurityFinding> findings)
    {
        string t = node.Type;
        string txt = node.Text?.Trim() ?? "";

        if (t.Contains("string") || t.Contains("string_literal") || t == "string_content")
        {
            string lower = txt.ToLowerInvariant();
            foreach (var secret in SecretsPatterns)
            {
                if (lower.Contains(secret.prefix))
                {
                    double confidence = Math.Min(0.7 + 0.05 * secret.prefix.Length, 0.92);
                    findings.Add(new SecurityFinding(
                        "SEC001_HARDCODED_SECRET",
                        $"CWE-798: Possible hardcoded {secret.label}.",
                        node.StartLine, "High", language, filePath,
                        new SourceSpan(node.StartLine, node.StartColumn, node.EndLine, node.EndColumn),
                        AnalysisReality.Heuristic, confidence
                    ));
                    break;
                }
            }
        }

        if (t.Contains("comment"))
        {
            string lower = txt.ToLowerInvariant();
            if (lower.Contains("todo") || lower.Contains("fixme") || lower.Contains("hack") ||
                lower.Contains("xxx") || lower.Contains("bug"))
            {
                string snippet = txt.Trim();
                if (snippet.Length > 40) snippet = snippet[..40];
                findings.Add(new SecurityFinding(
                    "SEC002_TODO_COMMENT",
                    $"CWE-546: Suspicious comment '{snippet}'.",
                    node.StartLine, "Info", language, filePath,
                    new SourceSpan(node.StartLine, node.StartColumn, node.EndLine, node.EndColumn),
                    AnalysisReality.Heuristic, 0.65
                ));
            }
        }

        foreach (var c in node.Children)
            WalkSecurity(c, language, filePath, findings);
    }

    private static readonly (string prefix, string label)[] SecretsPatterns = new[]
    {
        ("sk-live", "Stripe live API key"),
        ("sk-prod", "Stripe production API key"),
        ("sk_test", "Stripe test API key — still sensitive"),
        ("ghp_", "GitHub personal access token"),
        ("gho_", "GitHub OAuth token"),
        ("ghu_", "GitHub user token"),
        ("ghs_", "GitHub server token"),
        ("ghr_", "GitHub refresh token"),
        ("pk_live", "Stripe publishable live key"),
        ("api_key", "Generic API key"),
        ("api-secret", "Generic API secret"),
        ("secret_key", "Generic secret key"),
        ("private_key", "Private key"),
        ("-----BEGIN RSA", "RSA private key"),
        ("-----BEGIN EC", "EC private key"),
        ("-----BEGIN OPENSSH", "OpenSSH private key"),
        ("-----BEGIN DSA", "DSA private key"),
        ("AKIA", "AWS access key"),
        ("eyJ", "JWT token"),
        ("xoxb-", "Slack bot token"),
        ("xoxp-", "Slack user token"),
        ("xapp-", "Slack app token"),
        ("sk-", "OpenAI API key"),
    };
}
