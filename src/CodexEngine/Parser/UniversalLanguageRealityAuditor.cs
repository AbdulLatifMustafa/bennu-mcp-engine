using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CodexEngine.Parser;

public record AuditCapabilityResult(
    string Capability,
    CapabilityStatus Status,
    AnalysisMode Mode,
    string SourceEngine,
    double Confidence,
    string Provenance
);

public record AuditLanguageResult(
    string LanguageId,
    string GrammarName,
    IReadOnlyList<string> Extensions,
    bool NativeAvailable,
    string LevelClassification,
    IReadOnlyList<AuditCapabilityResult> Capabilities
);

public class UniversalLanguageRealityAuditor
{
    private readonly TreeSitterGrammarRegistry _registry;

    public UniversalLanguageRealityAuditor(TreeSitterGrammarRegistry? registry = null)
    {
        _registry = registry ?? TreeSitterGrammarRegistry.Instance;
    }

    // Languages with dedicated managed structural parsers (NOT ParseGeneric)
    private static readonly HashSet<string> ManagedStructural = new(StringComparer.OrdinalIgnoreCase)
        { "python", "typescript", "javascript", "rust" };

    public IReadOnlyList<AuditLanguageResult> RunAudit()
    {
        var results = new List<AuditLanguageResult>();
        var grammars = _registry.GetAllRegisteredGrammars();

        foreach (var grammar in grammars)
        {
            string langId = grammar.LanguageId;
            var entry = _registry.GetRuntimeEntry(langId);

            var caps = new List<AuditCapabilityResult>();

            bool isRoslynCs = langId == "csharp";
            bool hasManagedStructural = ManagedStructural.Contains(langId);

            string runtimeNote = $"Parse root='{entry.RootNodeType}', children={entry.NodeCount}, depth={entry.MaxDepth}";

            // ── Parser ──
            caps.Add(new AuditCapabilityResult(
                "Parser",
                entry.CapabilityStatus == GrammarCapabilityStatus.COMPILER_GRADE_SEMANTIC_INTELLIGENCE ? CapabilityStatus.REAL
                    : entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? CapabilityStatus.REAL
                    : entry.CapabilityStatus == GrammarCapabilityStatus.STRUCTURAL_AST_MANAGED ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.HEURISTIC,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.HEURISTIC_ANALYSIS,
                isRoslynCs ? "Roslyn CSharpSyntaxTree"
                    : entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? $"Native Tree-sitter ({grammar.GrammarName})"
                    : hasManagedStructural ? $"Managed structural tokenizer (NOT tree-sitter-{langId})"
                    : "ParseGeneric() — flat managed fallback",
                isRoslynCs ? 1.0 : (entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? 1.0 : (hasManagedStructural ? 0.7 : 0.1)),
                runtimeNote
            ));

            // ── AST ──
            caps.Add(new AuditCapabilityResult(
                "AST",
                isRoslynCs ? CapabilityStatus.REAL
                    : entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? CapabilityStatus.REAL
                    : (hasManagedStructural && entry.NodeCount > 0) ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : (entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST || hasManagedStructural) ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn SyntaxTree"
                    : entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? "Native Tree-sitter AST"
                    : hasManagedStructural ? "Managed Structural AST"
                    : $"translation_unit (flat, {entry.NodeCount} children — zero structural nodes)",
                isRoslynCs ? 1.0 : (entry.CapabilityStatus == GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST ? 1.0 : (hasManagedStructural ? 0.7 : 0.0)),
                runtimeNote
            ));

            // ── Symbols ──
            caps.Add(new AuditCapabilityResult(
                "Symbols",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn SemanticModel"
                    : hasManagedStructural ? "LexicalSemanticEngine (declaration registry)"
                    : "NONE",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.6 : 0.0,
                isRoslynCs ? "Full symbol table" : hasManagedStructural ? "Intra-file lexical scope chain" : "No symbol extraction"
            ));

            // ── Scopes ──
            caps.Add(new AuditCapabilityResult(
                "Scopes",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn Scope Graph"
                    : hasManagedStructural ? "LexicalSemanticEngine scope chain"
                    : "NONE",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.6 : 0.0,
                isRoslynCs ? "Full scope hierarchy" : hasManagedStructural ? "Module/Class/Function scopes — intra-file only" : "No scope support"
            ));

            // ── Types ──
            caps.Add(new AuditCapabilityResult(
                "Types",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.HEURISTIC
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn TypeInfo"
                    : hasManagedStructural ? "Annotation extraction only — NOT real type resolution"
                    : "NONE",
                isRoslynCs ? 1.0 : 0.0,
                isRoslynCs ? "Generics, nullable, inferred types" : hasManagedStructural ? "Type annotation strings — no inference" : "Unsupported"
            ));

            // ── References ──
            caps.Add(new AuditCapabilityResult(
                "References",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn SymbolBinding"
                    : hasManagedStructural ? "LexicalSemanticEngine scope-chain lookup (intra-file)"
                    : "NONE",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.5 : 0.0,
                isRoslynCs ? "Full cross-file" : hasManagedStructural ? "Intra-file only; unknown→UNRESOLVED; cross-file: UNSUPPORTED" : "No reference support"
            ));

            // ── Calls ──
            caps.Add(new AuditCapabilityResult(
                "Calls",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn InvocationExpression"
                    : hasManagedStructural ? "Call site DeclId binding (same-file only)"
                    : "NONE",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.5 : 0.0,
                isRoslynCs ? "Virtual dispatch, polymorphism" : hasManagedStructural ? "Same-file call graph; virtual dispatch: UNPROVEN" : "No call support"
            ));

            // ── CFG ──
            caps.Add(new AuditCapabilityResult(
                "CFG",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn ControlFlowAnalysis"
                    : hasManagedStructural ? "AST branch CFG (if/else TrueBranch/FalseBranch)"
                    : "NONE",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.5 : 0.0,
                isRoslynCs ? "Full CFG" : hasManagedStructural ? "Structural branching; exception flow: UNPROVEN" : "No CFG"
            ));

            // ── DFG ──
            caps.Add(new AuditCapabilityResult(
                "DFG",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.UNSUPPORTED,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.UNSUPPORTED,
                isRoslynCs ? "Roslyn DataFlowAnalysis"
                    : hasManagedStructural ? "LexicalSemanticEngine DeclId-based DFG"
                    : "NONE",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.5 : 0.0,
                isRoslynCs ? "Full inter-procedural DFG" : hasManagedStructural ? "Intra-procedural by DeclId; inter-procedural: UNSUPPORTED" : "No DFG"
            ));

            // ── Taint ──
            caps.Add(new AuditCapabilityResult(
                "Taint",
                isRoslynCs ? CapabilityStatus.REAL
                    : hasManagedStructural ? CapabilityStatus.PARTIAL
                    : CapabilityStatus.HEURISTIC,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS
                    : hasManagedStructural ? AnalysisMode.REAL_NATIVE_AST_ANALYSIS
                    : AnalysisMode.HEURISTIC_ANALYSIS,
                isRoslynCs ? "Roslyn Taint Engine"
                    : hasManagedStructural ? "LexicalSemanticEngine fixpoint taint"
                    : "SecurityAnalyzers regex patterns",
                isRoslynCs ? 1.0 : hasManagedStructural ? 0.5 : 0.2,
                isRoslynCs ? "Full inter-procedural taint"
                    : hasManagedStructural ? "Source→sink fixpoint (discriminating); inter-procedural: UNSUPPORTED"
                    : "Regex-based heuristic only"
            ));

            // ── Security ──
            caps.Add(new AuditCapabilityResult(
                "Security",
                isRoslynCs ? CapabilityStatus.REAL : CapabilityStatus.HEURISTIC,
                isRoslynCs ? AnalysisMode.REAL_COMPILER_ANALYSIS : AnalysisMode.HEURISTIC_ANALYSIS,
                isRoslynCs ? "Roslyn Security Analyzer" : "SecurityAnalyzers (regex pattern rules)",
                0.8,
                "Pattern-based: eval, SQL injection, secrets"
            ));

            // ── Cognitive ──
            caps.Add(new AuditCapabilityResult(
                "Cognitive",
                CapabilityStatus.REAL,
                AnalysisMode.REAL_SEMANTIC_ANALYSIS,
                "CognitiveBlackboardBridge",
                1.0,
                "Cognitive Blackboard Engine"
            ));

            results.Add(new AuditLanguageResult(
                grammar.LanguageId,
                grammar.GrammarName,
                grammar.FileExtensions,
                entry.RuntimeLibraryLoaded,
                entry.CapabilityStatus.ToString(),
                caps
            ));
        }

        GenerateReports(results);
        return results;
    }


    private void GenerateReports(IReadOnlyList<AuditLanguageResult> results)
    {
        string baseDir = AppContext.BaseDirectory;
        string workspaceRoot = baseDir;
        var di = new DirectoryInfo(baseDir);
        while (di != null)
        {
            if (di.GetFiles("*.sln").Any() || di.GetDirectories(".git").Any())
            {
                workspaceRoot = di.FullName;
                break;
            }
            di = di.Parent!;
        }

        string reportsDir = Path.Combine(workspaceRoot, "reports");
        Directory.CreateDirectory(reportsDir);

        string json = JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true });

        int compilerGrade = results.Count(r => r.LevelClassification == "COMPILER_GRADE_SEMANTIC_INTELLIGENCE");
        int partial       = results.Count(r => r.LevelClassification == "PARTIAL_SEMANTIC_INTELLIGENCE");
        int parserOnly    = results.Count(r => r.LevelClassification == "PARSER_ONLY_MANAGED_FALLBACK");
        int registryOnly  = results.Count(r => r.LevelClassification == "REGISTRY_ONLY");
        int unsupported   = results.Count(r => r.LevelClassification == "UNSUPPORTED");

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# Universal Language Reality Audit Report");
        sb.AppendLine($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC\n");
        sb.AppendLine("## Summary");
        sb.AppendLine($"| Metric | Count |");
        sb.AppendLine($"| :--- | :--- |");
        sb.AppendLine($"| Total Registered Languages | {results.Count} |");
        sb.AppendLine($"| COMPILER_GRADE_SEMANTIC_INTELLIGENCE | {compilerGrade} |");
        sb.AppendLine($"| PARTIAL_SEMANTIC_INTELLIGENCE | {partial} |");
        sb.AppendLine($"| PARSER_ONLY_MANAGED_FALLBACK | {parserOnly} |");
        sb.AppendLine($"| REGISTRY_ONLY | {registryOnly} |");
        sb.AppendLine($"| UNSUPPORTED | {unsupported} |");
        sb.AppendLine();
        sb.AppendLine("## Per-Language Classification");
        sb.AppendLine("| LanguageId | Grammar | Classification | NativeAvailable |");
        sb.AppendLine("| :--- | :--- | :--- | :--- |");

        foreach (var item in results)
        {
            sb.AppendLine($"| `{item.LanguageId}` | `{item.GrammarName}` | **{item.LevelClassification}** | `{item.NativeAvailable}` |");
        }

        string content = sb.ToString();
        foreach (string dir in new[] { baseDir, reportsDir }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            File.WriteAllText(Path.Combine(dir, "REALITY_REPORT.json"), json);
            File.WriteAllText(Path.Combine(dir, "REALITY_REPORT.md"), content);
            File.WriteAllText(Path.Combine(dir, "LANGUAGE_CAPABILITY_MATRIX.md"), content);
            File.WriteAllText(Path.Combine(dir, "BACKEND_SEMANTIC_AUDIT.md"), content);
        }
    }
}
