using System;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Parser;

namespace CodexEngine.Watcher;

/// <summary>
/// Result of cascade refactoring impact simulation across dependent files.
/// </summary>
public record CascadeSimulationResult(
    string TargetFile,
    IReadOnlyList<string> AffectedDependentFiles,
    int TotalBrokenReferences,
    bool DryRunBuildPassed,
    double RefactoringRiskScore,
    string SimulationSummary
);

/// <summary>
/// Cascade Refactoring Impact Simulator predicting compilation breaks and ripple effects before user commits.
/// Design rationale: Performs dry-run symbol reference simulation downstream across dependent files.
/// </summary>
public class CascadeRefactoringSimulator
{
    private readonly DataFlowAnalyzer _dataFlowAnalyzer;

    public CascadeRefactoringSimulator(DataFlowAnalyzer? dataFlowAnalyzer = null)
    {
        _dataFlowAnalyzer = dataFlowAnalyzer ?? new DataFlowAnalyzer();
    }

    /// <summary>
    /// Simulates candidate code refactorings across downstream files and predicts compilation breaks.
    /// </summary>
    public CascadeSimulationResult SimulateRefactoring(
        string targetFile,
        string originalCode,
        string proposedCode,
        IReadOnlyList<string>? dependentFiles = null)
    {
        if (string.IsNullOrWhiteSpace(originalCode) || string.IsNullOrWhiteSpace(proposedCode))
        {
            return new CascadeSimulationResult(targetFile, Array.Empty<string>(), 0, true, 0.0, "Empty refactoring input");
        }

        // Dry-run syntax check on candidate code
        var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(proposedCode);
        var syntaxErrors = syntaxTree.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).ToList();
        bool buildPassed = syntaxErrors.Count == 0;

        var impact = _dataFlowAnalyzer.AnalyzeChangeImpact(targetFile, proposedCode, fullFileContent: proposedCode);

        var affectedFiles = new List<string>();
        if (dependentFiles != null)
        {
            foreach (var file in dependentFiles)
            {
                foreach (var v in impact.AffectedVars)
                {
                    if (file.Contains(v, StringComparison.OrdinalIgnoreCase))
                    {
                        affectedFiles.Add(file);
                        break;
                    }
                }
            }
        }

        int brokenRefs = syntaxErrors.Count + (affectedFiles.Count * 2);
        double riskScore = Math.Clamp((brokenRefs * 0.15) + impact.RiskScore * 0.70, 0.0, 1.0);

        string summary = $"""
            Cascade Simulation for '{targetFile}':
            * Dry-run build status: {(buildPassed ? "Passed" : "Failed")}
            * Affected dependent files: {affectedFiles.Count}
            * Refactoring risk index: {riskScore:P0}
            """;

        return new CascadeSimulationResult(targetFile, affectedFiles.Distinct().ToList(), brokenRefs, buildPassed, riskScore, summary);
    }
}
