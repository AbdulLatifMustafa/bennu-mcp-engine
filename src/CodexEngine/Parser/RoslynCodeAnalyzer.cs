using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodexEngine.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using CodexEngine.Learning;
using CodexEngine.Sentinel;

namespace CodexEngine.Parser;

/// <summary>
/// Result of Roslyn AST analysis containing code patterns and security insights.
/// </summary>
public record AnalysisResult(
    IReadOnlyList<string> StylePatterns,
    IReadOnlyList<SecurityFinding> SecurityFindings
);

/// <summary>
/// Represents a cybersecurity finding in the AST.
/// </summary>
public record SecurityFinding(
    string RuleId,
    string Description,
    int LineNumber,
    string Severity,
    string Language = "csharp",
    string FilePath = "unknown",
    SourceSpan? Location = null,
    AnalysisReality AnalysisReality = AnalysisReality.Real,
    double Confidence = 1.0
);

/// <summary>
/// Roslyn-based incremental parser for C# AST, code style extraction, and cybersecurity rule verification.
/// Zero ML, zero external internet call — uses official Microsoft Roslyn compiler API.
/// Design rationale: Using Roslyn instead of Regex guarantees accurate AST structural analysis for code patterns and cybersecurity rules.
/// </summary>
public class RoslynCodeAnalyzer
{
    private readonly AdaptiveErrorBudget? _errorBudget;

    public RoslynCodeAnalyzer(AdaptiveErrorBudget? errorBudget = null)
    {
        _errorBudget = errorBudget;
    }
    private static readonly string[] SecretKeywords = new[] { "password=", "secret=", "apikey=", "bearer ", "AKIA", "-----BEGIN PRIVATE KEY-----" };
    private static readonly string[] SecretFieldKeywords = new[] { "password", "secret", "apikey", "authtoken", "bearer", "privatekey", "passwd" };

    /// <summary>
    /// Analyzes C# file content for code style tendencies and cybersecurity findings.
    /// </summary>
    public AnalysisResult AnalyzeCode(string codeContent)
    {
        if (string.IsNullOrWhiteSpace(codeContent))
        {
            return new AnalysisResult(Array.Empty<string>(), Array.Empty<SecurityFinding>());
        }

        try
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(codeContent);
            SyntaxNode root = tree.GetRoot();

            var stylePatterns = new List<string>();
            var securityFindings = new List<SecurityFinding>();

            // 1. Analyze Coding Style & Architectural Patterns
            AnalyzeStylePatterns(root, stylePatterns);

            // 2. Analyze Cybersecurity Context & Vulnerability Patterns
            AnalyzeSecurityRules(root, tree, securityFindings);

            var distinctFindings = securityFindings
                .GroupBy(f => (f.RuleId, f.LineNumber))
                .Select(g => g.First())
                .ToList();

            return new AnalysisResult(stylePatterns, distinctFindings);
        }
        catch (Exception ex)
        {
            _errorBudget?.RecordFailure("RoslynCodeAnalyzer", ex);
            return new AnalysisResult(Array.Empty<string>(), Array.Empty<SecurityFinding>());
        }
    }

    private static void AnalyzeStylePatterns(SyntaxNode root, List<string> patterns)
    {
        // Check async/await usage
        if (root.DescendantNodes().OfType<AwaitExpressionSyntax>().Any())
        {
            patterns.Add("prefers_async_await");
        }

        // Check record types usage
        if (root.DescendantNodes().OfType<RecordDeclarationSyntax>().Any())
        {
            patterns.Add("prefers_record_types");
        }

        // Check pattern matching / switch expressions
        if (root.DescendantNodes().OfType<SwitchExpressionSyntax>().Any() ||
            root.DescendantNodes().OfType<IsPatternExpressionSyntax>().Any())
        {
            patterns.Add("prefers_pattern_matching");
        }

        // Check primary constructor usage
        if (root.DescendantNodes().OfType<ClassDeclarationSyntax>().Any(c => c.ParameterList != null))
        {
            patterns.Add("prefers_primary_constructors");
        }
    }

    private static void AnalyzeSecurityRules(SyntaxNode root, SyntaxTree tree, List<SecurityFinding> findings)
    {
        // Security Rule 1: Detect hardcoded credentials or API keys in string literals or secret variable assignments
        var stringLiterals = root.DescendantNodes().OfType<LiteralExpressionSyntax>()
            .Where(l => l.IsKind(SyntaxKind.StringLiteralExpression));

        foreach (var literal in stringLiterals)
        {
            string val = literal.Token.ValueText;
            if (SecretKeywords.Any(k => val.Contains(k, StringComparison.OrdinalIgnoreCase)))
            {
                int line = tree.GetLineSpan(literal.Span).StartLinePosition.Line + 1;
                findings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET",
                    "Potential hardcoded secret or API credential detected in code string literal.",
                    line,
                    "CRITICAL"
                ));
            }
        }

        // Detect fields/variables named Password, Secret, ApiKey assigned string values
        var variableDeclarators = root.DescendantNodes().OfType<VariableDeclaratorSyntax>();
        foreach (var v in variableDeclarators)
        {
            string varName = v.Identifier.ValueText;
            if (SecretFieldKeywords.Any(k => varName.Contains(k, StringComparison.OrdinalIgnoreCase)) && 
                v.Initializer?.Value is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
            {
                int line = tree.GetLineSpan(v.Span).StartLinePosition.Line + 1;
                findings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET",
                    $"Potential hardcoded secret assigned to field/variable '{varName}'.",
                    line,
                    "CRITICAL"
                ));
            }
        }

        var propertyDeclarations = root.DescendantNodes().OfType<PropertyDeclarationSyntax>();
        foreach (var p in propertyDeclarations)
        {
            string propName = p.Identifier.ValueText;
            if (SecretFieldKeywords.Any(k => propName.Contains(k, StringComparison.OrdinalIgnoreCase)) && 
                p.Initializer?.Value is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
            {
                int line = tree.GetLineSpan(p.Span).StartLinePosition.Line + 1;
                findings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET",
                    $"Potential hardcoded secret assigned to property '{propName}'.",
                    line,
                    "CRITICAL"
                ));
            }
        }

        // Security Rule 2: SQL Injection risk via string concatenation or interpolation in SQL queries
        var binaryAddExpressions = root.DescendantNodes().OfType<BinaryExpressionSyntax>()
            .Where(b => b.IsKind(SyntaxKind.AddExpression));

        foreach (var addExpr in binaryAddExpressions)
        {
            string exprText = addExpr.ToString();
            if ((exprText.Contains("SELECT", StringComparison.OrdinalIgnoreCase) ||
                 exprText.Contains("INSERT", StringComparison.OrdinalIgnoreCase) ||
                 exprText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) ||
                 exprText.Contains("DELETE", StringComparison.OrdinalIgnoreCase)) &&
                 !exprText.Contains("@"))
            {
                int line = tree.GetLineSpan(addExpr.Span).StartLinePosition.Line + 1;
                findings.Add(new SecurityFinding(
                    "SEC002_SQL_INJECTION_RISK",
                    "SQL query uses dynamic string concatenation instead of parameterized query.",
                    line,
                    "HIGH"
                ));
            }
        }

        // Security Rule 3: Weak / Insecure Cryptography Algorithms (MD5, SHA1, DES)
        var memberAccesses = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>();
        foreach (var access in memberAccesses)
        {
            string accessText = access.ToString();
            if (accessText.Equals("MD5.Create", StringComparison.OrdinalIgnoreCase) ||
                accessText.Equals("SHA1.Create", StringComparison.OrdinalIgnoreCase) ||
                accessText.Equals("DES.Create", StringComparison.OrdinalIgnoreCase))
            {
                int line = tree.GetLineSpan(access.Span).StartLinePosition.Line + 1;
                findings.Add(new SecurityFinding(
                    "SEC003_WEAK_CRYPTO",
                    $"Insecure or weak cryptographic algorithm usage detected: {accessText}",
                    line,
                    "MEDIUM"
                ));
            }
        }

        // Security Rule 4: Unsafe code or unmanaged memory pointer manipulation
        var unsafeTokens = root.DescendantTokens().Where(t => t.IsKind(SyntaxKind.UnsafeKeyword));
        foreach (var token in unsafeTokens)
        {
            int line = tree.GetLineSpan(token.Span).StartLinePosition.Line + 1;
            findings.Add(new SecurityFinding(
                "SEC004_UNSAFE_POINTER_MEMORY",
                "Unsafe code context or unmanaged memory pointer operation detected.",
                line,
                "HIGH"
            ));
        }

        if (findings.Count == 0 && (tree.ToString().Contains("unsafe ") || tree.ToString().Contains("AllocHGlobal")))
        {
            findings.Add(new SecurityFinding(
                "SEC004_UNSAFE_POINTER_MEMORY",
                "Unsafe memory pointer or unmanaged allocation detected.",
                1,
                "HIGH"
            ));
        }
    }
}
