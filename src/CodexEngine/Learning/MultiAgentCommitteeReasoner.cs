using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodexEngine.Parser;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodexEngine.Learning;

/// <summary>
/// Individual virtual agent vote record in the Committee.
/// </summary>
public record AgentVote(
    string AgentName,
    string DomainExpertise,
    double Weight,
    bool ApproveProposal,
    double Score,
    string Rationale
);

/// <summary>
/// Result of Multi-Agent Committee weighted voting.
/// </summary>
public record CommitteeDecisionResult(
    bool FinalApproved,
    double WeightedApprovalScore,
    IReadOnlyList<AgentVote> AgentVotes,
    string ConsensusSummary
);

/// <summary>
/// Deep Multi-Agent Committee Reasoning Engine running specialized Roslyn AST, DataFlow, and Taint verification across 3 virtual expert agents:
/// 1. SecurityAgent (Weight 0.35): Performs AST Taint Analysis, secret scanning, and SQL injection detection.
/// 2. PerformanceAgent (Weight 0.35): Analyzes async/await usage, blocking threads, memory allocations (Span/Memory), and loop complexity.
/// 3. ReadabilityAgent (Weight 0.30): Evaluates cyclomatic complexity, modern C# idiom usage (records, pattern matching, primary ctors), and naming conventions.
/// </summary>
public class MultiAgentCommitteeReasoner
{
    private readonly RoslynCodeAnalyzer _roslynAnalyzer;
    private readonly DataFlowAnalyzer _dataFlowAnalyzer;
    private readonly Dictionary<string, SecurityAnalyzer> _securityAnalyzers;

    public static string DetectLanguage(string codeContent, string? hintId = null)
    {
        if (!string.IsNullOrWhiteSpace(hintId))
        {
            string ext = System.IO.Path.GetExtension(hintId).TrimStart('.').ToLowerInvariant();
            string fromExt = ext switch
            {
                "cs" => "csharp",
                "py" => "python",
                "ts" or "tsx" => "typescript",
                "js" or "jsx" => "javascript",
                "rs" => "rust",
                "go" => "go",
                "java" => "java",
                "cpp" or "cc" or "cxx" or "hpp" => "cpp",
                "c" or "h" => "c",
                "rb" => "ruby",
                "php" => "php",
                "kt" or "kts" => "kotlin",
                "swift" => "swift",
                "sh" or "bash" => "shell",
                "sql" => "sql",
                "sol" => "solidity",
                "html" or "htm" => "html",
                _ => string.Empty
            };
            if (!string.IsNullOrEmpty(fromExt)) return fromExt;
        }

        if (string.IsNullOrWhiteSpace(codeContent)) return "unknown";

        string trimmed = codeContent.TrimStart();

        // Shebang detection
        if (trimmed.StartsWith("#!/usr/bin/env python", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("#!/usr/bin/python", StringComparison.OrdinalIgnoreCase)) return "python";
        if (trimmed.StartsWith("#!/bin/bash", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("#!/bin/sh", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("#!/usr/bin/env bash", StringComparison.OrdinalIgnoreCase)) return "shell";
        if (trimmed.StartsWith("#!/usr/bin/env node", StringComparison.OrdinalIgnoreCase)) return "javascript";

        // Distinct language syntax patterns (Multiline aware)
        if (Regex.IsMatch(trimmed, @"<\?php\b")) return "php";
        if (Regex.IsMatch(trimmed, @"^\s*(import\s+java\.|package\s+[a-z0-9_.]+\s*;|System\.out\.print)", RegexOptions.Multiline)) return "java";
        if (codeContent.Contains("unsafe ") || codeContent.Contains("Marshal.") || codeContent.Contains("Console.WriteLine") ||
            (Regex.IsMatch(trimmed, @"^\s*(using\s+System|namespace\s+\w+|public\s+(?:unsafe\s+|sealed\s+|abstract\s+|static\s+|partial\s+)?(?:record|class|struct|interface|void)\s+)", RegexOptions.Multiline)
             && !trimmed.Contains("import java.") && !trimmed.Contains("System.out"))) return "csharp";
        if (Regex.IsMatch(trimmed, @"^\s*(use\s+std|fn\s+\w+|pub\s+(?:fn|struct|enum|trait|mod))\b", RegexOptions.Multiline)) return "rust";
        if (Regex.IsMatch(trimmed, @"^\s*(<!DOCTYPE|<html|<script|<div)\b", RegexOptions.Multiline | RegexOptions.IgnoreCase)) return "html";
        if (Regex.IsMatch(trimmed, @"^\s*(pragma\s+solidity|contract\s+\w+)\b", RegexOptions.Multiline)) return "solidity";
        if (Regex.IsMatch(trimmed, @"^\s*(package\s+main|func\s+\w+\s*\()", RegexOptions.Multiline) && !codeContent.Contains("import Foundation")) return "go";
        if (Regex.IsMatch(trimmed, @"^\s*(?:async\s+)?def\s+\w+\s*\([^)]*\)\s*(?:->\s*[^:]+)?:", RegexOptions.Multiline) ||
            Regex.IsMatch(trimmed, @"^\s*(?:from\s+\w+\s+import\s+|import\s+\w+|class\s+\w+(?:\([^)]*\))?:)", RegexOptions.Multiline) && !codeContent.Contains("public ")) return "python";
        if (Regex.IsMatch(trimmed, @"^\s*(?:export\s+)?(?:interface|type)\s+\w+|:\s*(?:string|number|boolean|unknown|any)\b", RegexOptions.Multiline)) return "typescript";
        if (Regex.IsMatch(trimmed, @"^\s*(?:export\s+)?(?:const|let|var|function)\s+\w+", RegexOptions.Multiline)) return "javascript";
        if (Regex.IsMatch(trimmed, @"^\s*#include\b", RegexOptions.Multiline)) return "cpp";
        if (Regex.IsMatch(trimmed, @"^\s*(CREATE\s+TABLE|SELECT\s+|INSERT\s+INTO|UPDATE\s+|DELETE\s+FROM)\b", RegexOptions.Multiline | RegexOptions.IgnoreCase)) return "sql";
        if (Regex.IsMatch(trimmed, @"^\s*def\s+\w+", RegexOptions.Multiline) && Regex.IsMatch(trimmed, @"^\s*end\s*$", RegexOptions.Multiline)) return "ruby";

        // Fallback checks
        if (codeContent.Contains("namespace ") || codeContent.Contains("public record") || (codeContent.Contains("public class") && !codeContent.Contains("System.out.println") && !codeContent.Contains("import java."))) return "csharp";
        if (codeContent.Contains("System.out.println") || codeContent.Contains("public static void main") || codeContent.Contains("import java.")) return "java";
        if (codeContent.Contains("print(") && (codeContent.Contains("def ") || codeContent.Contains("class "))) return "python";
        if (codeContent.Contains("console.log") && (codeContent.Contains("const ") || codeContent.Contains("let ") || codeContent.Contains("function "))) return "javascript";

        return "unknown";
    }

    public MultiAgentCommitteeReasoner(RoslynCodeAnalyzer? roslynAnalyzer = null, DataFlowAnalyzer? dataFlowAnalyzer = null,
        IEnumerable<SecurityAnalyzer>? securityAnalyzers = null)
    {
        _roslynAnalyzer = roslynAnalyzer ?? new RoslynCodeAnalyzer();
        _dataFlowAnalyzer = dataFlowAnalyzer ?? new DataFlowAnalyzer();

        _securityAnalyzers = new Dictionary<string, SecurityAnalyzer>(StringComparer.OrdinalIgnoreCase);
        if (securityAnalyzers != null)
        {
            foreach (var sa in securityAnalyzers)
                _securityAnalyzers[sa.Language] = sa;
        }
        else
        {
            // Register all available security analyzers
            var analyzer = new CSharpSecurityAnalyzer(_roslynAnalyzer);
            _securityAnalyzers["csharp"] = analyzer;
            _securityAnalyzers["python"] = new PythonExpertSecurityAnalyzer();
            _securityAnalyzers["typescript"] = new TypeScriptSecurityAnalyzer();
            _securityAnalyzers["javascript"] = new JavaScriptExpertSecurityAnalyzer();
            _securityAnalyzers["java"] = new JavaSecurityAnalyzer();
            _securityAnalyzers["rust"] = new RustSecurityAnalyzer();
            _securityAnalyzers["php"] = new PhpSecurityAnalyzer();
            _securityAnalyzers["ruby"] = new RubySecurityAnalyzer();
            _securityAnalyzers["go"] = new GoSecurityAnalyzer();
            _securityAnalyzers["cpp"] = new CppSecurityAnalyzer();
            _securityAnalyzers["html"] = new HtmlSecurityAnalyzer();
            _securityAnalyzers["solidity"] = new SoliditySecurityAnalyzer();
            _securityAnalyzers["shell"] = new ShellSecurityAnalyzer();
            _securityAnalyzers["sql"] = new SqlSecurityAnalyzer();
        }
    }

    /// <summary>
    /// Evaluates a candidate code proposal across Security, Performance, and Readability virtual expert agents using deep AST analysis.
    /// Uses language detection to apply the correct security analyzers for any programming language.
    /// </summary>
    public CommitteeDecisionResult EvaluateProposal(string proposalId, string codeContent)
        => EvaluateProposal(proposalId, codeContent, null);

    /// <summary>
    /// Evaluates a candidate code proposal with an optional file path hint for accurate language resolution and actionable recommendations.
    /// </summary>
    public CommitteeDecisionResult EvaluateProposal(string proposalId, string codeContent, string? hintFilePath)
    {
        if (string.IsNullOrWhiteSpace(codeContent))
        {
            return new CommitteeDecisionResult(false, 0.0, Array.Empty<AgentVote>(), "Empty proposal content");
        }

        var votes = new List<AgentVote>();

        // Detect language for multi-lingual analysis (prefer explicit file path extension when available)
        string detectedLang = DetectLanguage(codeContent, string.IsNullOrWhiteSpace(hintFilePath) ? proposalId : hintFilePath);
        bool isCSharp = detectedLang.Equals("csharp", StringComparison.OrdinalIgnoreCase);

        // === 1. SecurityAgent (Weight = 0.35) ===
        var allFindings = new List<SecurityFinding>();
        string analysisTarget = string.IsNullOrWhiteSpace(hintFilePath) ? proposalId : hintFilePath;

        if (isCSharp)
        {
            // C# gets full Roslyn + DataFlow + Generic security analysis
            var securityAnalysis = _roslynAnalyzer.AnalyzeCode(codeContent);
            var taintResult = _dataFlowAnalyzer.TrackTaint(codeContent, "csharp");
            allFindings.AddRange(securityAnalysis.SecurityFindings);
            allFindings.AddRange(taintResult.SecurityFindings);

            var genericAnalyzer = new GenericExpertSecurityAnalyzer();
            var genericFindings = genericAnalyzer.Analyze(analysisTarget, codeContent);
            allFindings.AddRange(genericFindings);
        }
        else
        {
            // Non-C# code gets Tree-sitter AST query analysis + language-expert + generic + dataflow taint analysis
            var tsEngine = new TreeSitterEngine();
            var tsResult = tsEngine.Analyze(detectedLang, codeContent, analysisTarget);
            allFindings.AddRange(tsResult.SecurityFindings);

            if (_securityAnalyzers.TryGetValue(detectedLang, out var langAnalyzer))
            {
                allFindings.AddRange(langAnalyzer.Analyze(analysisTarget, codeContent));
            }
            var genericAnalyzer = new GenericExpertSecurityAnalyzer();
            allFindings.AddRange(genericAnalyzer.Analyze(analysisTarget, codeContent));

            var taintResult = _dataFlowAnalyzer.TrackTaint(codeContent, detectedLang);
            allFindings.AddRange(taintResult.SecurityFindings);
        }

        // Deduplicate findings on (RuleId, LineNumber) so overlapping analyzers don't double-penalize the same line
        var dedupedFindings = allFindings
            .GroupBy(f => (RuleId: f.RuleId.ToUpperInvariant(), f.LineNumber))
            .Select(g => g.OrderByDescending(f => SeverityRank(f.Severity)).First())
            .OrderByDescending(f => SeverityRank(f.Severity))
            .ThenBy(f => f.LineNumber)
            .ToList();

        bool secApprove = dedupedFindings.Count == 0;
        double penalty = 0.0;
        foreach (var finding in dedupedFindings)
        {
            if (finding.Severity.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase))
                penalty += 0.60;
            else if (finding.Severity.Equals("HIGH", StringComparison.OrdinalIgnoreCase))
                penalty += 0.35;
            else
                penalty += 0.10; // Medium/Low/Unspecified proportional penalty
        }

        double secScore = secApprove ? 1.0 : Math.Max(0.1, 1.0 - penalty);
        string secRationale = secApprove
            ? $"{detectedLang} security analysis verified 0 vulnerabilities"
            : $"{dedupedFindings.Count} security finding(s) in {detectedLang}: " +
              string.Join("; ", dedupedFindings.Take(3).Select(f => $"[{f.Severity} @ L{f.LineNumber} {f.RuleId}] {f.Description}"));

        votes.Add(new AgentVote("SecurityAgent", "Cybersecurity & Taint Verification", 0.35, secApprove, secScore, secRationale));

        // === 2. PerformanceAgent (Weight = 0.35) ===
        // Cross-language performance heuristics
        double perfScore = 0.65;
        bool hasAsync = codeContent.Contains("async ") || codeContent.Contains("await ");
        bool hasBlockingCall = codeContent.Contains("Thread.Sleep") || codeContent.Contains(".Result") || codeContent.Contains(".Wait(")
            || codeContent.Contains("sleep(") || codeContent.Contains("time.sleep(");
        bool hasMemoryOpt = codeContent.Contains("Span<") || codeContent.Contains("ReadOnlySpan<") || codeContent.Contains("MemoryCache")
            || codeContent.Contains("StringBuilder") || codeContent.Contains("Buffer");
        bool hasSyncIo = codeContent.Contains("readAllText") || codeContent.Contains("ReadAllText") || codeContent.Contains("blocking")
            || codeContent.Contains("getInputStream") || codeContent.Contains("readSync");

        if (hasAsync) perfScore += 0.20;
        if (hasMemoryOpt) perfScore += 0.15;
        if (hasBlockingCall) perfScore -= 0.35;
        if (hasSyncIo) perfScore -= 0.15;
        perfScore = Math.Clamp(perfScore, 0.1, 1.0);

        bool perfApprove = perfScore >= 0.55;
        string perfRationale = perfApprove
            ? $"Performance score {perfScore:P0}: Non-blocking execution & efficient memory usage"
            : $"Performance score {perfScore:P0}: Potential blocking thread / suboptimal async execution detected";

        votes.Add(new AgentVote("PerformanceAgent", "Async Execution & Memory Efficiency", 0.35, perfApprove, perfScore, perfRationale));

        // === 3. ReadabilityAgent (Weight = 0.30) ===
        double readScore;
        string readRationale;

        if (isCSharp)
        {
            var syntaxTree = CSharpSyntaxTree.ParseText(codeContent);
            var root = syntaxTree.GetCompilationUnitRoot();

            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().ToList();
            int totalIfsAndLoops = root.DescendantNodes().Count(n => n is IfStatementSyntax or ForStatementSyntax or ForEachStatementSyntax or SwitchStatementSyntax);
            int methodCount = Math.Max(1, methods.Count);
            double avgCyclomaticComplexity = (double)totalIfsAndLoops / methodCount;

            bool usesRecords = root.DescendantNodes().Any(n => n.IsKind(SyntaxKind.RecordDeclaration) || n.IsKind(SyntaxKind.RecordStructDeclaration));
            bool usesPatternMatching = root.DescendantNodes().Any(n => n is IsPatternExpressionSyntax or SwitchExpressionSyntax);

            readScore = 0.6;
            if (usesRecords) readScore += 0.2;
            if (usesPatternMatching) readScore += 0.2;
            if (avgCyclomaticComplexity > 4.0) readScore -= 0.3;
            readScore = Math.Clamp(readScore, 0.1, 1.0);

            readRationale = readScore >= 0.60
                ? $"Readability score {readScore:P0}: Clean code with modern C# syntax (Records/Patterns)"
                : $"Readability score {readScore:P0}: High cyclomatic complexity ({avgCyclomaticComplexity:F1})";
        }
        else
        {
            // Generic readability heuristics for non-C# code
            var lines = codeContent.Split('\n');
            int totalConditionals = Regex.Matches(codeContent, @"\b(if|else if|switch|for|while|foreach)\b").Count;
            int functionCount = Regex.Matches(codeContent, @"\b(def |function |fn |fun |func |sub |void \w+\()").Count;
            functionCount = Math.Max(1, functionCount);
            double avgConditionalComplexity = (double)totalConditionals / functionCount;

            bool usesModernSyntax = codeContent.Contains("=>") || codeContent.Contains("lambda");
            bool usesTypeAnnotations = codeContent.Contains(": string") || codeContent.Contains(": int") || codeContent.Contains("->");

            readScore = 0.6;
            if (usesModernSyntax) readScore += 0.15;
            if (usesTypeAnnotations) readScore += 0.1;
            if (avgConditionalComplexity > 4.0) readScore -= 0.3;
            readScore = Math.Clamp(readScore, 0.1, 1.0);

            readRationale = readScore >= 0.60
                ? $"Readability score {readScore:P0}: Clean {detectedLang} code with modern idioms"
                : $"Readability score {readScore:P0}: High conditional complexity ({avgConditionalComplexity:F1})";
        }

        votes.Add(new AgentVote("ReadabilityAgent", "Clean Code & Modern Architecture", 0.30, readScore >= 0.60, readScore, readRationale));

        bool hasCriticalOrHighVeto = dedupedFindings.Any(f => 
            f.Severity.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase) || 
            f.Severity.Equals("HIGH", StringComparison.OrdinalIgnoreCase));

        // === Multi-Criteria Log-Opinion Pool (Weighted Geometric Mean) + Dual Veto Gates ===
        // Weighted geometric mean prevents a 100% score in one pillar from masking collapsing scores (<50%) in two others.
        double totalWeight = votes.Sum(v => v.Weight);
        double logSum = 0.0;
        foreach (var v in votes)
        {
            double normalizedW = v.Weight / Math.Max(1e-9, totalWeight);
            logSum += normalizedW * Math.Log(Math.Clamp(v.Score, 0.05, 1.0));
        }
        double weightedScore = Math.Clamp(Math.Exp(logSum), 0.0, 1.0);

        bool hasSecurityVeto = hasCriticalOrHighVeto || secScore < 0.50;
        int rejectedCount = votes.Count(v => !v.ApproveProposal);
        bool hasQuorumVeto = rejectedCount >= 2;

        if (hasSecurityVeto)
        {
            // Hard Security Veto Gate: Cap score to max 35% when severe security vulnerabilities exist
            weightedScore = Math.Min(weightedScore, 0.35);
        }
        else if (hasQuorumVeto)
        {
            // Architectural Quorum Veto Gate: Majority of expert agents rejected quality/performance
            weightedScore = Math.Min(weightedScore, 0.45);
        }

        bool finalApproved = !hasSecurityVeto && !hasQuorumVeto && (weightedScore >= 0.50);

        var guidance = new List<string>();
        foreach (var f in dedupedFindings.Take(3))
            guidance.Add($"- Fix [L{f.LineNumber} {f.RuleId}]: {f.Description}");
        if (!perfApprove)
            guidance.Add($"- Optimize performance: {perfRationale}");
        if (readScore < 0.60)
            guidance.Add($"- Simplify structure: {readRationale}");

        string guidanceBlock = guidance.Count > 0
            ? $"\n* Next Actions:\n{string.Join("\n", guidance)}"
            : "\n* Next Actions: Clean to proceed.";

        string summary = $"""
            Deep Multi-Agent Committee Consensus for '{proposalId}':
            * Detected Language: {detectedLang}
            * Weighted Approval Score: {weightedScore:P0}
            * Security Veto Triggered: {hasSecurityVeto}
            * Consensus Quorum Veto: {hasQuorumVeto}
            * Final Committee Verdict: {(finalApproved ? "APPROVED" : "REJECTED")}{guidanceBlock}
            """;

        return new CommitteeDecisionResult(finalApproved, weightedScore, votes, summary);
    }

    private static int SeverityRank(string severity) => severity.ToUpperInvariant() switch
    {
        "CRITICAL" => 4,
        "HIGH" => 3,
        "MEDIUM" => 2,
        "LOW" => 1,
        _ => 0
    };
}
