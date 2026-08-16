using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

// ─────────────────────────────────────────────────────────────────────────────
// Native Runtime Capability — tracks each step in the native loading chain
// independently.  Never collapses multiple stages into a single bool.
// ─────────────────────────────────────────────────────────────────────────────

public enum NativeParseStatus
{
    /// <summary>tree-sitter.dll / libtree-sitter.so could not be loaded.</summary>
    NATIVE_RUNTIME_UNAVAILABLE,

    /// <summary>Runtime loaded; no per-language grammar asset was found on disk.</summary>
    GRAMMAR_NOT_FOUND,

    /// <summary>Grammar asset file was found but NativeLibrary.TryLoad() returned false.</summary>
    GRAMMAR_LOAD_FAILED,

    /// <summary>Grammar DLL loaded; the expected language symbol (e.g. tree_sitter_go) was not exported.</summary>
    LANGUAGE_SYMBOL_NOT_FOUND,

    /// <summary>Language symbol obtained; ts_parser_new() or ts_parser_set_language() failed.</summary>
    PARSER_CREATION_FAILED,

    /// <summary>Parser created; ts_parser_parse_string() returned null or a degenerate tree.</summary>
    NATIVE_PARSE_FAILED,

    /// <summary>Full native pipeline succeeded and AST was produced with >= 1 child node.</summary>
    NATIVE_AST_VERIFIED,

    /// <summary>Parse produced a tree but it has zero structural children (flat root only).</summary>
    NATIVE_AST_FLAT
}

/// <summary>
/// Immutable evidence record returned by NativeTreeSitterRuntime.TryParseNative().
/// 
/// This record carries full provenance for every stage of the native loading chain.
/// The caller (NativeFallbackRouter) decides what to do with it.
/// NativeTreeSitterRuntime itself performs NO fallback.
/// </summary>
public record NativeParseResult(
    string LanguageId,
    string GrammarName,

    // Stage 1: Runtime
    bool RuntimeLoaded,
    string RuntimePath,
    string? RuntimeError,

    // Stage 2: Grammar Asset Discovery
    bool GrammarAssetFound,
    string? GrammarAssetPath,

    // Stage 3: Grammar DLL Load
    bool GrammarDllLoaded,
    string? GrammarDllError,

    // Stage 4: Language Symbol Resolution
    bool LanguageSymbolResolved,
    string LanguageSymbolName,
    string? LanguageSymbolError,

    // Stage 5: Parser Creation
    bool ParserCreated,
    string? ParserCreationError,

    // Stage 6: Parse Execution
    bool ParseExecuted,
    string? ParseExecutionError,

    // Stage 7: AST Inspection
    bool AstProduced,
    string RootNodeType,
    int ChildNodeCount,
    int MaxAstDepth,
    TreeSitterNode? NativeAstRoot,

    // Final Status
    NativeParseStatus Status,
    string StatusRationale
)
{
    /// <summary>True only when Status == NATIVE_AST_VERIFIED.</summary>
    public bool IsFullSuccess => Status == NativeParseStatus.NATIVE_AST_VERIFIED;
}

/// <summary>
/// Multi-file semantic analysis capability — distinguishes sub-capabilities
/// instead of collapsing everything to SUPPORTED / UNSUPPORTED.
/// </summary>
public record MultiFileCapabilityEvidence(
    string LanguageId,
    int FileCount,

    // Per sub-capability
    string ImportGraphStatus,          // PROVEN / PARTIAL / UNPROVEN / UNSUPPORTED
    string CrossFileFileDiscovery,     // PROVEN / PARTIAL / UNPROVEN / UNSUPPORTED
    string CrossFileSymbolBinding,     // PROVEN / PARTIAL / UNPROVEN / UNSUPPORTED
    string CrossFileReferenceStatus,   // RESOLVED / UNRESOLVED / UNSUPPORTED
    string InterProceduralDFG,         // PROVEN / UNPROVEN / UNSUPPORTED
    string InterProceduralTaint,       // PROVEN / UNPROVEN / UNSUPPORTED
    string OverallCrossFileStatus,     // PROVEN / PARTIAL / UNSUPPORTED
    string Rationale
);

/// <summary>
/// Semantic capability evidence — kept separate from NativeParseResult so that
/// Parser classification != Semantic classification.
/// </summary>
public record SemanticCapabilityEvidence(
    string LanguageId,
    string ParserClassification,          // COMPILER_GRADE / STRUCTURAL_AST_MANAGED / PARSER_ONLY_MANAGED_FALLBACK
    string SemanticClassification,        // COMPILER_GRADE_SEMANTIC_INTELLIGENCE / PARTIAL_SEMANTIC_INTELLIGENCE / …
    string SymbolExtraction,
    string ScopeResolution,
    string IntraFileReferenceResolution,
    string CrossFileReferenceResolution,
    string TypeResolution,
    string CallGraph,
    string CFG,
    string IntraProceduralDFG,
    string InterProceduralDFG,
    string IntraProceduralTaint,
    string InterProceduralTaint,
    string CrossFileAnalysis,
    string CognitiveIntegration,
    string Rationale
);

/// <summary>
/// Grammar discovery result — one per language, fully independent of semantic caps.
/// </summary>
public record GrammarDiscoveryResult(
    string LanguageId,
    string GrammarName,
    bool GrammarExpected,
    bool GrammarFound,
    string? GrammarPath,
    bool LoadAttempted,
    bool LoadSucceeded,
    string? LoadError,
    bool SymbolResolved,
    string SymbolName,
    bool ParserCreated,
    bool ParseExecuted,
    bool AstProduced,
    string AstSummary,
    NativeParseStatus Status
);
