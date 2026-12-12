using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodexEngine.Parser;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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
/// Design rationale: Extracts removed/renamed declared symbols and runs multi-file Roslyn / AST reference verification across dependent files.
/// </summary>
public class CascadeRefactoringSimulator
{
    private readonly DataFlowAnalyzer _dataFlowAnalyzer;

    private static readonly HashSet<string> MissingSymbolDiagnosticIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "CS0103", "CS0117", "CS1061", "CS0246", "CS7036", "CS1501"
    };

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

        bool isCSharp = string.IsNullOrWhiteSpace(targetFile) || targetFile.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

        // 1. Target syntax check & removed/renamed symbol extraction
        int syntaxErrorCount = 0;
        var removedSymbols = new List<string>();
        SyntaxTree? proposedSyntaxTree = null;

        if (isCSharp)
        {
            var originalTree = CSharpSyntaxTree.ParseText(originalCode, path: targetFile);
            proposedSyntaxTree = CSharpSyntaxTree.ParseText(proposedCode, path: targetFile);
            syntaxErrorCount = proposedSyntaxTree.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error);

            var origSymbols = ExtractCSharpDeclaredNames(originalTree.GetCompilationUnitRoot());
            var propSymbols = ExtractCSharpDeclaredNames(proposedSyntaxTree.GetCompilationUnitRoot());
            removedSymbols.AddRange(origSymbols.Where(s => !propSymbols.Contains(s)));
        }
        else
        {
            string lang = TreeSitterPolyglotAnalyzer.DetectLanguage(targetFile);
            var origDecls = Regex.Matches(originalCode, @"\b(?:def|func|function|fn|class|interface|type)\s+([a-zA-Z_][a-zA-Z0-9_]*)")
                .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            var propDecls = Regex.Matches(proposedCode, @"\b(?:def|func|function|fn|class|interface|type)\s+([a-zA-Z_][a-zA-Z0-9_]*)")
                .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            removedSymbols.AddRange(origDecls.Where(s => !propDecls.Contains(s)));

            var ast = TreeSitterNative.Parse(lang, proposedCode);
            if (ast == null || ast.Type.Equals("ERROR", StringComparison.OrdinalIgnoreCase))
                syntaxErrorCount = 1;
        }

        var impact = _dataFlowAnalyzer.AnalyzeChangeImpact(targetFile, proposedCode, fullFileContent: proposedCode);

        // 2. Scan dependent files (on-disk real reference analysis + optional multi-file Roslyn compilation)
        var affectedFiles = new List<string>();
        int verifiedDiskBrokenRefs = 0;
        int heuristicBrokenRefs = 0;
        var csharpTrees = new List<SyntaxTree>();
        if (proposedSyntaxTree != null) csharpTrees.Add(proposedSyntaxTree);

        if (dependentFiles != null)
        {
            foreach (var file in dependentFiles)
            {
                if (string.IsNullOrWhiteSpace(file)) continue;

                if (File.Exists(file))
                {
                    string depContent = File.ReadAllText(file);
                    int fileBrokenRefs = 0;
                    foreach (var removed in removedSymbols)
                    {
                        var refMatches = Regex.Matches(depContent, @"\b" + Regex.Escape(removed) + @"\b");
                        fileBrokenRefs += refMatches.Count;
                    }

                    if (isCSharp && file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    {
                        csharpTrees.Add(CSharpSyntaxTree.ParseText(depContent, path: file));
                    }

                    if (fileBrokenRefs > 0)
                    {
                        affectedFiles.Add(file);
                        verifiedDiskBrokenRefs += fileBrokenRefs;
                    }
                }
                else
                {
                    // Synthetic filename fallback (when caller passes symbolic dependent paths not present on disk)
                    bool touchesVar = impact.AffectedVars.Any(v => file.Contains(v, StringComparison.OrdinalIgnoreCase)) ||
                                      removedSymbols.Any(s => file.Contains(s, StringComparison.OrdinalIgnoreCase));
                    if (touchesVar)
                    {
                        affectedFiles.Add(file);
                        heuristicBrokenRefs += removedSymbols.Count > 0 ? removedSymbols.Count : 1;
                    }
                }
            }
        }

        // 3. Multi-file C# semantic cross-reference check when compiling target + real dependent files together
        if (isCSharp && csharpTrees.Count > 1 && removedSymbols.Count > 0)
        {
            var mscorlib = ResolveCoreLibReference();
            var compilation = CSharpCompilation.Create(
                "CascadeDryRun",
                csharpTrees,
                mscorlib != null ? new[] { mscorlib } : Array.Empty<MetadataReference>());

            var removedSet = removedSymbols.ToHashSet(StringComparer.Ordinal);
            foreach (var diag in compilation.GetDiagnostics())
            {
                if (diag.Severity == DiagnosticSeverity.Error &&
                    MissingSymbolDiagnosticIds.Contains(diag.Id) &&
                    diag.Location.SourceTree != null &&
                    !string.Equals(diag.Location.SourceTree.FilePath, targetFile, StringComparison.OrdinalIgnoreCase))
                {
                    string msg = diag.GetMessage();
                    if (removedSet.Any(sym => msg.Contains(sym, StringComparison.Ordinal)))
                    {
                        string depPath = diag.Location.SourceTree.FilePath;
                        if (!affectedFiles.Contains(depPath, StringComparer.OrdinalIgnoreCase))
                            affectedFiles.Add(depPath);
                    }
                }
            }
        }

        int brokenRefs = syntaxErrorCount + verifiedDiskBrokenRefs + heuristicBrokenRefs;
        // Build fails cleanly on target syntax errors OR verified compiler/symbol breaks in real dependent files
        bool buildPassed = syntaxErrorCount == 0 && verifiedDiskBrokenRefs == 0;
        double riskScore = Math.Clamp((brokenRefs * 0.20) + impact.RiskScore * 0.65, 0.0, 1.0);

        string removedNote = removedSymbols.Count > 0
            ? $"\n* Removed/renamed symbols: {string.Join(", ", removedSymbols.Take(6))}"
            : string.Empty;

        string summary = $"""
            Cascade Simulation for '{targetFile}':
            * Dry-run build status: {(buildPassed ? "Passed" : "Failed")}
            * Affected dependent files: {affectedFiles.Count}
            * Broken references: {brokenRefs}
            * Refactoring risk index: {riskScore:P0}{removedNote}
            """;

        return new CascadeSimulationResult(targetFile, affectedFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), brokenRefs, buildPassed, riskScore, summary);
    }

    private static HashSet<string> ExtractCSharpDeclaredNames(CompilationUnitSyntax root)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case TypeDeclarationSyntax t:
                    names.Add(t.Identifier.ValueText);
                    break;
                case MethodDeclarationSyntax m:
                    names.Add(m.Identifier.ValueText);
                    break;
                case PropertyDeclarationSyntax p:
                    names.Add(p.Identifier.ValueText);
                    break;
            }
        }
        return names;
    }

    private static MetadataReference? ResolveCoreLibReference()
    {
        var tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (!string.IsNullOrEmpty(tpa))
        {
            foreach (string path in tpa.Split(Path.PathSeparator))
            {
                if (Path.GetFileName(path).Equals("System.Private.CoreLib.dll", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                    return MetadataReference.CreateFromFile(path);
            }
        }
        return null;
    }
}
