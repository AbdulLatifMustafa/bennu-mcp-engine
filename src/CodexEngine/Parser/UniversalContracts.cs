using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public enum SymbolKind
{
    Namespace,
    Class,
    Interface,
    Struct,
    Method,
    Field,
    Property,
    Variable,
    Parameter
}

public enum ReferenceKind
{
    Inherits,
    Implements,
    Calls,
    Reads,
    Writes,
    Imports
}

public enum FlowNodeKind
{
    Entry,
    Exit,
    Statement,
    BranchCondition,
    Call
}

public enum DataFlowKind
{
    Assignment,
    ParameterPassing,
    ReturnValue,
    TaintPropagation,
    ParameterFlow,
    ReturnFlow,
    ArgumentFlow,
    FieldFlow,
    AliasFlow
}

public enum AnalysisCoverage
{
    Full,           // Syntactic + Semantic + DataFlow
    Partial,        // Syntactic + DataFlow
    SyntaxOnly,     // AST Nodes only
    PatternOnly,    // Regex / String Match fallback
    Unsupported     // No rules applied
}

public enum AnalysisReality
{
    Real,
    Heuristic,
    Partial,
    Unavailable
}

public enum ResolutionStatus
{
    RESOLVED,
    PARTIALLY_RESOLVED,
    AMBIGUOUS,
    UNRESOLVED,
    UNSUPPORTED,
    STATISTICALLY_RESOLVED,
    INFERRED,
    DYNAMIC
}

public enum CallKind
{
    DIRECT_CALL,
    METHOD_CALL,
    CONSTRUCTOR_CALL,
    FUNCTION_REFERENCE,
    CALLBACK,
    ASYNC_CALL,
    DYNAMIC_CALL,
    UNRESOLVED_CALL
}

public enum SemanticRealityLevel
{
    COMPILER_GRADE_SEMANTIC_INTELLIGENCE,
    DEEP_SEMANTIC_INTELLIGENCE,
    PARTIAL_SEMANTIC_INTELLIGENCE,
    NATIVE_AST_INTELLIGENCE,
    STRUCTURAL_INTELLIGENCE,
    PARSER_ONLY,
    UNSUPPORTED
}

public record SourceSpan(
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn
);

public record UniversalSymbol(
    string Id,
    string Name,
    SymbolKind Kind,
    string Language,
    string FilePath,
    SourceSpan Location,
    string? ParentSymbolId = null,
    ResolutionStatus ResolutionStatus = ResolutionStatus.RESOLVED,
    string? NativeNodeId = null,
    string? DeclarationId = null,
    string? ScopeId = null,
    string Provenance = "AST Pattern",
    AnalysisMode AnalysisMode = AnalysisMode.REAL_NATIVE_AST_ANALYSIS
);

public record UniversalReference(
    string FromSymbolId,
    string ToSymbolId,
    ReferenceKind Kind,
    SourceSpan Location,
    ResolutionStatus ResolutionStatus = ResolutionStatus.RESOLVED,
    string? NativeNodeId = null,
    string? ReferencedName = null,
    string? DeclarationId = null,
    bool IsCrossFile = false,
    bool IsImported = false,
    bool IsAlias = false
);

public record UniversalScope(
    string Id,
    string Language,
    string FilePath,
    SourceSpan Location,
    string? ParentScopeId,
    ResolutionStatus ResolutionStatus = ResolutionStatus.RESOLVED,
    string ScopeKind = "Block"
);

public record UniversalCall(
    string CallerSymbolId,
    string? CalleeSymbolId,
    string CalleeName,
    SourceSpan Location,
    bool IsResolved,
    CallKind Kind = CallKind.DIRECT_CALL,
    ResolutionStatus ResolutionStatus = ResolutionStatus.RESOLVED,
    string? NativeNodeId = null
);

public record ParserAnalysisResult(
    string Language,
    AnalysisReality Reality,
    bool HasRealSyntaxTree,
    int NodeCount,
    IReadOnlyList<string> Diagnostics
);

public record ControlFlowNode(
    string Id,
    FlowNodeKind Kind,
    string FilePath,
    SourceSpan Location,
    string CodeText,
    string? NativeNodeId = null
);

public record UniversalFlowNode(
    string Id,
    FlowNodeKind Kind,
    string FilePath,
    SourceSpan Location,
    string CodeText
);

public record ControlFlowEdge(
    string FromNodeId,
    string ToNodeId,
    string EdgeLabel
);

public record ControlFlowGraph(
    string FunctionId,
    IReadOnlyList<ControlFlowNode> Nodes,
    IReadOnlyList<ControlFlowEdge> Edges,
    AnalysisReality Reality = AnalysisReality.Unavailable
);

public record TaintStep(
    string VariableName,
    int LineNumber,
    string Description
);

public record TaintPath(
    string Source,
    IReadOnlyList<TaintStep> Steps,
    string Sink,
    double Confidence,
    AnalysisReality Reality,
    string Provenance = "AST DataFlow"
);

public enum TypeKind
{
    Primitive,
    Class,
    Interface,
    Struct,
    Enum,
    Generic,
    Unknown
}

public enum AnalysisConfidence
{
    High,
    Medium,
    Low,
    Uncertain
}

public record SyntaxRoot(
    string NodeText,
    IReadOnlyList<TreeSitterNode> Children
);

public record UniversalType(
    string TypeId,
    string Name,
    TypeKind Kind,
    IReadOnlyList<UniversalType> GenericArguments,
    bool IsNullable,
    string? SourceSymbolId,
    ResolutionStatus ResolutionStatus = ResolutionStatus.RESOLVED,
    string? InferredFrom = null
);

public record DataFlowEdge(
    string Source,
    string Target,
    DataFlowKind FlowKind,
    SourceSpan Location,
    double Confidence
);

public record DataFlowGraph(
    IReadOnlyList<DataFlowEdge> Edges
);

public record UniversalSemanticModel(
    string FilePath,
    string Language,
    SyntaxRoot Root,
    IReadOnlyList<UniversalSymbol> Symbols,
    IReadOnlyList<UniversalReference> References,
    IReadOnlyList<UniversalScope> Scopes,
    IReadOnlyList<UniversalType> Types,
    IReadOnlyList<UniversalCall> Calls,
    ControlFlowGraph ControlFlow,
    DataFlowGraph DataFlow,
    IReadOnlyList<TaintPath> TaintPaths,
    AnalysisConfidence Confidence
);
