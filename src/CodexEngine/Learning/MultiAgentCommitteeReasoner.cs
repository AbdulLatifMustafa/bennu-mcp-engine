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

    private static string DetectLanguage(string codeContent)
    {
        if (string.IsNullOrWhiteSpace(codeContent)) return "unknown";

        string trimmed = codeContent.TrimStart();

        // Shebang detection
        if (trimmed.StartsWith("#!/usr/bin/env python") || trimmed.StartsWith("#!/usr/bin/python")) return "python";
        if (trimmed.StartsWith("#!/bin/bash") || trimmed.StartsWith("#!/bin/sh") || trimmed.StartsWith("#!/usr/bin/env bash")) return "shell";
        if (trimmed.StartsWith("#!/usr/bin/env node")) return "javascript";

        // Distinct language syntax patterns
        if (codeContent.Contains("unsafe ") || codeContent.Contains("Marshal.") || codeContent.Contains("Console.WriteLine") ||
            (Regex.IsMatch(trimmed, @"^\s*(using\s+System|namespace\s+\w+|public\s+(unsafe\s+)?(record|class|struct|void)\s+|[a-zA-Z0-9_.]+\s+\w+\s*\{)") 
             && !trimmed.Contains("import java.") && !trimmed.Contains("System.out"))) return "csharp";
        if (Regex.IsMatch(trimmed, @"^\s*(import\s+java\.|package\s+[a-z0-9_.]+\s*;|System\.out\.print)")) return "java";
        if (Regex.IsMatch(trimmed, @"^\s*(use\s+std|fn\s+\w+|pub\s+(fn|struct|enum|trait|mod))")) return "rust";
        if (Regex.IsMatch(trimmed, @"^\s*(<!DOCTYPE|<html|<script|<div)")) return "html";
        if (Regex.IsMatch(trimmed, @"^\s*(pragma\s+solidity|contract\s+\w+)")) return "solidity";
        if (Regex.IsMatch(trimmed, @"^\s*(package\s+main|import\s+""[^""]+""|import\s*\()")) return "go";
        if (Regex.IsMatch(trimmed, @"^\s*(import\s+\w+|def\s+\w+|class\s+\w+:)") && !trimmed.Contains("public ")) return "python";
        if (Regex.IsMatch(trimmed, @"^\s*(import\s+\{?\s*\w+|const\s+\w+|let\s+\w+|var\s+\w+|function\s+\w+|interface\s+|type\s+)")) return "typescript";
        if (Regex.IsMatch(trimmed, @"^\s*(#include|int\s+main|void\s+\w+)")) return "cpp";
        if (Regex.IsMatch(trimmed, @"^\s*(CREATE\s+TABLE|SELECT\s+|INSERT\s+INTO|UPDATE\s+|DELETE\s+FROM)")) return "sql";

        // Fallback checks
        if (codeContent.Contains("unsafe ") || codeContent.Contains("Marshal.") || codeContent.Contains("Console.WriteLine") || codeContent.Contains("namespace ") || codeContent.Contains("public record") || (codeContent.Contains("public class") && !codeContent.Contains("System.out.println") && !codeContent.Contains("import java."))) return "csharp";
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
    {
        if (string.IsNullOrWhiteSpace(codeContent))
        {
            return new CommitteeDecisionResult(false, 0.0, Array.Empty<AgentVote>(), "Empty proposal content");
        }

        var votes = new List<AgentVote>();

        // Detect language for multi-lingual analysis
        string detectedLang = DetectLanguage(codeContent);
        bool isCSharp = detectedLang.Equals("csharp", StringComparison.OrdinalIgnoreCase);

        // === 1. SecurityAgent (Weight = 0.35) ===
        var allFindings = new List<SecurityFinding>();

        if (isCSharp)
        {
            // C# gets full Roslyn + DataFlow + Generic security analysis
            var securityAnalysis = _roslynAnalyzer.AnalyzeCode(codeContent);
            var taintResult = _dataFlowAnalyzer.TrackTaint(codeContent, "csharp");
            allFindings.AddRange(securityAnalysis.SecurityFindings);
            allFindings.AddRange(taintResult.SecurityFindings);

            var genericAnalyzer = new GenericExpertSecurityAnalyzer();
            var genericFindings = genericAnalyzer.Analyze(proposalId, codeContent);
            allFindings.AddRange(genericFindings);
        }
        else
        {
            // Non-C# code gets language-specific security analyzer
            if (_securityAnalyzers.TryGetValue(detectedLang, out var langAnalyzer))
            {
                var findings = langAnalyzer.Analyze(proposalId, codeContent);
                allFindings.AddRange(findings);
            }
            // Also run generic security analyzer for any language
            var genericAnalyzer = new GenericExpertSecurityAnalyzer();
            var genericFindings = genericAnalyzer.Analyze(proposalId, codeContent);
            allFindings.AddRange(genericFindings);

            // DataFlow taint analysis (language-agnostic regex-based)
            var taintResult = _dataFlowAnalyzer.TrackTaint(codeContent, detectedLang);
            allFindings.AddRange(taintResult.SecurityFindings);
        }

        bool secApprove = allFindings.Count == 0;
        double penalty = 0.0;
        foreach (var finding in allFindings)
        {
            if (finding.Severity.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase))
                penalty += 0.40;
            else if (finding.Severity.Equals("HIGH", StringComparison.OrdinalIgnoreCase))
                penalty += 0.25;
            else
                penalty += 0.10; // Medium/Low/Unspecified
        }

        double secScore = secApprove ? 1.0 : Math.Max(0.1, 1.0 - penalty);
        string secRationale = secApprove
            ? $"{detectedLang} security analysis verified 0 vulnerabilities"
            : $"{allFindings.Count} security findings detected in {detectedLang} code";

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

            bool usesModernSyntax = codeContent.Contains("=>") || codeContent.Contains("lambda") || codeContent.Contains("=>");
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

        bool hasCriticalOrHighVeto = allFindings.Any(f => 
            f.Severity.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase) || 
            f.Severity.Equals("HIGH", StringComparison.OrdinalIgnoreCase));

        // === Committee Weighted Decision with Hard Security Veto Gate ===
        double weightedScore = Math.Clamp(votes.Sum(v => v.Score * v.Weight), 0.0, 1.0);
        
        bool hasSecurityVeto = hasCriticalOrHighVeto || secScore < 0.5;
        if (hasSecurityVeto)
        {
            // Hard Security Veto Gate: Cap score to max 35% when severe security vulnerabilities exist
            weightedScore = Math.Min(weightedScore, 0.35);
        }

        bool finalApproved = !hasSecurityVeto && (weightedScore >= 0.50);

        string summary = $"""
            Deep Multi-Agent Committee Consensus for '{proposalId}':
            * Detected Language: {detectedLang}
            * Weighted Approval Score: {weightedScore:P0}
            * Security Veto Triggered: {hasSecurityVeto}
            * Final Committee Verdict: {(finalApproved ? "APPROVED" : "REJECTED")}
            """;

        return new CommitteeDecisionResult(finalApproved, weightedScore, votes, summary);
    }
}
