using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public enum AnalysisMode
{
    REAL_COMPILER_ANALYSIS,
    REAL_LANGUAGE_SERVER_ANALYSIS,
    REAL_NATIVE_AST_ANALYSIS,
    REAL_SEMANTIC_ANALYSIS,
    PARTIAL_SEMANTIC_ANALYSIS,
    HEURISTIC_ANALYSIS,
    PATTERN_ONLY_ANALYSIS,
    UNSUPPORTED
}

public enum CapabilityStatus
{
    REAL,
    PARTIAL,
    HEURISTIC,
    PATTERN_ONLY,
    UNSUPPORTED,
    UNVERIFIED
}

public record SemanticResult<T>(
    T Value,
    AnalysisMode Mode,
    string SourceEngine,
    double Confidence,
    string ResolutionStatus,
    string Provenance,
    string? NativeNodeId = null,
    string? FilePath = null,
    SourceSpan? Location = null
);

public interface ILanguageSemanticBackend
{
    string LanguageId { get; }

    SemanticResult<SyntaxRoot> Parse(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<UniversalSymbol>> ExtractSymbols(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<UniversalScope>> ResolveScopes(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<UniversalType>> ResolveTypes(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<UniversalReference>> ResolveReferences(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<UniversalCall>> ResolveCalls(string filePath, string codeContent);

    SemanticResult<ControlFlowGraph> BuildCFG(string filePath, string codeContent);

    SemanticResult<DataFlowGraph> BuildDFG(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<TaintPath>> PerformTaintAnalysis(string filePath, string codeContent);

    SemanticResult<IReadOnlyList<SecurityFinding>> RunSecurityAnalysis(string filePath, string codeContent);

    SemanticResult<UniversalSemanticModel> GetFullSemanticModel(string filePath, string codeContent);
}
