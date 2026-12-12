using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CodexEngine.Parser;

// ─── Fallback / Generic Adapter ─────────────────────────────────────────────

public class GenericLanguageAdapter : ILanguageAdapter
{
    public string LanguageId => "unknown";

    public bool CanHandle(string filePath) => false;

    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        // Even for unknown languages, run the generic expert security analyzer
        // to catch universal patterns: hardcoded secrets, eval, dangerous commands.
        var expertAnalyzer = ExpertSecurityAnalyzerRegistry.Resolve("generic", filePath);
        var findings = expertAnalyzer.Analyze(filePath, codeContent);
        return new PolyglotResult("unknown", Array.Empty<string>(), findings, null, "DEGRADED_HEURISTIC_ANALYSIS");
    }

    public IReadOnlyList<UniversalSymbol> ExtractSymbols(string filePath, string codeContent) => Array.Empty<UniversalSymbol>();

    public IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string filePath, string codeContent) => Array.Empty<UniversalFlowNode>();

    public AnalysisCoverage GetCoverageLevel(string analysisArea) => AnalysisCoverage.Unsupported;

    public UniversalSemanticModel GetSemanticModel(string filePath, string codeContent)
    {
        return new UniversalSemanticModel(
            filePath,
            "unknown",
            new SyntaxRoot(codeContent, Array.Empty<TreeSitterNode>()),
            Array.Empty<UniversalSymbol>(),
            Array.Empty<UniversalReference>(),
            Array.Empty<UniversalScope>(),
            Array.Empty<UniversalType>(),
            Array.Empty<UniversalCall>(),
            new ControlFlowGraph("global", Array.Empty<ControlFlowNode>(), Array.Empty<ControlFlowEdge>(), AnalysisReality.Unavailable),
            new DataFlowGraph(Array.Empty<DataFlowEdge>()),
            Array.Empty<TaintPath>(),
            AnalysisConfidence.Uncertain
        );
    }
}

// ─── C# Language Adapter ───────────────────────────────────────────────────

public class CSharpLanguageAdapter : ILanguageAdapter
{
    private readonly CSharpSemanticBackend _backend;
    private readonly RoslynCodeAnalyzer _roslynAnalyzer;

    public CSharpLanguageAdapter(CSharpSemanticBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _roslynAnalyzer = new RoslynCodeAnalyzer();
    }

    public string LanguageId => "csharp";

    public bool CanHandle(string filePath) => Path.GetExtension(filePath).Equals(".cs", StringComparison.OrdinalIgnoreCase);

    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        var roslynRes = _roslynAnalyzer.AnalyzeCode(codeContent);
        SemanticEnrichment? semantic = null;
        try
        {
            semantic = _backend.BuildSemanticEnrichment(filePath, codeContent);
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"[Semantic] C# Roslyn enrichment failed for {Path.GetFileName(filePath)}: {ex.Message}");
        }
        return new PolyglotResult("csharp", roslynRes.StylePatterns, roslynRes.SecurityFindings, null, "REAL_COMPILER_ANALYSIS", semantic);
    }

    public IReadOnlyList<UniversalSymbol> ExtractSymbols(string filePath, string codeContent) => _backend.ExtractSymbols(filePath, codeContent).Value;

    public IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string filePath, string codeContent)
    {
        var cfg = _backend.BuildCFG(filePath, codeContent).Value;
        return cfg.Nodes.Select(n => new UniversalFlowNode(n.Id, n.Kind, n.FilePath, n.Location, n.CodeText)).ToList();
    }

    public AnalysisCoverage GetCoverageLevel(string analysisArea) => AnalysisCoverage.Full;

    public UniversalSemanticModel GetSemanticModel(string filePath, string codeContent) => _backend.GetFullSemanticModel(filePath, codeContent).Value;
}

// ─── Python Language Adapter ─────────────────────────────────────────────────

public class PythonLanguageAdapter : ILanguageAdapter
{
    private readonly PythonSemanticBackend _backend;
    private readonly TreeSitterEngine _tsEngine;

    public PythonLanguageAdapter(PythonSemanticBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _tsEngine = new TreeSitterEngine();
    }

    public string LanguageId => "python";

    public bool CanHandle(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext == ".py" || ext == ".pyw" || ext == ".ipynb";
    }

    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        var result = _tsEngine.Analyze("python", codeContent, filePath);
        return result;
    }

    public IReadOnlyList<UniversalSymbol> ExtractSymbols(string filePath, string codeContent) => _backend.ExtractSymbols(filePath, codeContent).Value;

    public IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string filePath, string codeContent)
    {
        var cfg = _backend.BuildCFG(filePath, codeContent).Value;
        return cfg.Nodes.Select(n => new UniversalFlowNode(n.Id, n.Kind, n.FilePath, n.Location, n.CodeText)).ToList();
    }

    public AnalysisCoverage GetCoverageLevel(string analysisArea) => AnalysisCoverage.Partial;

    public UniversalSemanticModel GetSemanticModel(string filePath, string codeContent) => _backend.GetFullSemanticModel(filePath, codeContent).Value;
}

// ─── TypeScript Language Adapter ──────────────────────────────────────────────

public class TypeScriptLanguageAdapter : ILanguageAdapter
{
    private readonly TypeScriptSemanticBackend _backend;
    private readonly TreeSitterEngine _tsEngine;

    public TypeScriptLanguageAdapter(TypeScriptSemanticBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _tsEngine = new TreeSitterEngine();
    }

    public string LanguageId => "typescript";

    public bool CanHandle(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext == ".ts" || ext == ".tsx" || ext == ".js" || ext == ".jsx";
    }

    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        var result = _tsEngine.Analyze("typescript", codeContent, filePath);
        return result;
    }

    public IReadOnlyList<UniversalSymbol> ExtractSymbols(string filePath, string codeContent) => _backend.ExtractSymbols(filePath, codeContent).Value;

    public IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string filePath, string codeContent)
    {
        var cfg = _backend.BuildCFG(filePath, codeContent).Value;
        return cfg.Nodes.Select(n => new UniversalFlowNode(n.Id, n.Kind, n.FilePath, n.Location, n.CodeText)).ToList();
    }

    public AnalysisCoverage GetCoverageLevel(string analysisArea) => AnalysisCoverage.Partial;

    public UniversalSemanticModel GetSemanticModel(string filePath, string codeContent) => _backend.GetFullSemanticModel(filePath, codeContent).Value;
}

// ─── Rust Language Adapter ───────────────────────────────────────────────────

public class RustLanguageAdapter : ILanguageAdapter
{
    private readonly RustSemanticBackend _backend;
    private readonly TreeSitterEngine _tsEngine;

    public RustLanguageAdapter(RustSemanticBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _tsEngine = new TreeSitterEngine();
    }

    public string LanguageId => "rust";

    public bool CanHandle(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext == ".rs";
    }

    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        var result = _tsEngine.Analyze("rust", codeContent, filePath);
        return result;
    }

    public IReadOnlyList<UniversalSymbol> ExtractSymbols(string filePath, string codeContent) => _backend.ExtractSymbols(filePath, codeContent).Value;

    public IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string filePath, string codeContent)
    {
        var cfg = _backend.BuildCFG(filePath, codeContent).Value;
        return cfg.Nodes.Select(n => new UniversalFlowNode(n.Id, n.Kind, n.FilePath, n.Location, n.CodeText)).ToList();
    }

    public AnalysisCoverage GetCoverageLevel(string analysisArea) => AnalysisCoverage.Partial;

    public UniversalSemanticModel GetSemanticModel(string filePath, string codeContent) => _backend.GetFullSemanticModel(filePath, codeContent).Value;
}
