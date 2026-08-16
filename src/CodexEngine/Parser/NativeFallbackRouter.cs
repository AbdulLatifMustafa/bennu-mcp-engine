using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

/// <summary>
/// Routes parse requests after NativeTreeSitterRuntime returns a NativeParseResult.
///
/// The router knows the precise reason native failed and selects the appropriate
/// managed fallback — or reports UNSUPPORTED when no managed fallback exists.
///
/// This keeps NativeTreeSitterRuntime pure (native-only) while centralising
/// the fallback decision and its audit trail.
/// </summary>
public class NativeFallbackRouter
{
    private static readonly Lazy<NativeFallbackRouter> _instance = new(() => new NativeFallbackRouter());
    public static NativeFallbackRouter Instance => _instance.Value;

    // Languages that have dedicated managed structural parsers
    private static readonly HashSet<string> _managedStructural = new(StringComparer.OrdinalIgnoreCase)
        { "python", "typescript", "javascript", "rust" };

    public record RouterResult(
        string LanguageId,
        NativeParseResult NativeResult,      // Full native evidence (always present)
        bool FallbackUsed,
        string FallbackKind,                  // NONE | MANAGED_STRUCTURAL | MANAGED_GENERIC | ROSLYN
        TreeSitterNode? AstRoot,
        string RootNodeType,
        int ChildNodeCount,
        int MaxAstDepth,
        bool MeaningfulStructure,
        string GrammarTierClassification,     // NATIVE_TREE_SITTER_AST | STRUCTURAL_AST_MANAGED | PARSER_ONLY_MANAGED_FALLBACK | COMPILER_GRADE
        string FallbackRationale
    );

    /// <summary>
    /// Route a parse request:
    ///  1. Try native via NativeTreeSitterRuntime.TryParseNative().
    ///  2. On failure, route to managed fallback appropriate for the language.
    ///  3. Return full RouterResult preserving both native failure evidence and fallback result.
    /// </summary>
    public RouterResult Route(
        string languageId,
        string grammarName,
        string sourceCode,
        NativeGrammarDiscovery? discovery = null)
    {
        // ── Step 1: Try Native ─────────────────────────────────────────────
        NativeParseResult nativeResult = NativeTreeSitterRuntime.TryParseNative(
            languageId, grammarName, sourceCode, discovery);

        // C# is never routed here — it uses Roslyn directly.
        if (languageId.Equals("csharp", StringComparison.OrdinalIgnoreCase))
        {
            // ParseManaged on C# returns a flat tree from ParseGeneric — that is expected.
            // Grammar-tier classification is COMPILER_GRADE because Roslyn, not ParseManaged, is the real parser.
            return FallbackResult(languageId, nativeResult, sourceCode,
                "ROSLYN_COMPILER",
                "COMPILER_GRADE",
                "C# parsing is performed by Roslyn — native Tree-sitter not required.");
        }

        if (nativeResult.IsFullSuccess)
        {
            return new RouterResult(
                LanguageId: languageId,
                NativeResult: nativeResult,
                FallbackUsed: false,
                FallbackKind: "NONE",
                AstRoot: nativeResult.NativeAstRoot,
                RootNodeType: nativeResult.RootNodeType,
                ChildNodeCount: nativeResult.ChildNodeCount,
                MaxAstDepth: nativeResult.MaxAstDepth,
                MeaningfulStructure: nativeResult.ChildNodeCount > 0,
                GrammarTierClassification: "NATIVE_TREE_SITTER_AST",
                FallbackRationale: "Native parse succeeded — no fallback required."
            );
        }

        // ── Step 2: Select managed fallback ───────────────────────────────
        if (_managedStructural.Contains(languageId))
        {
            // Python / TypeScript / JavaScript / Rust — have dedicated managed parsers
            TreeSitterNode? managed = ParseManagedStructural(languageId, sourceCode);
            string fallbackKind = languageId switch
            {
                "python"                     => "MANAGED_PYTHON_TOKENIZER",
                "typescript" or "javascript" => "MANAGED_TYPESCRIPT_TOKENIZER",
                "rust"                       => "MANAGED_RUST_TOKENIZER",
                _                            => "MANAGED_STRUCTURAL_TOKENIZER"
            };

            int children  = managed?.Children.Count ?? 0;
            int depth     = managed != null ? MaxDepth(managed, 0) : 0;
            bool structural = children > 0;

            return new RouterResult(
                LanguageId: languageId,
                NativeResult: nativeResult,
                FallbackUsed: true,
                FallbackKind: fallbackKind,
                AstRoot: managed,
                RootNodeType: managed?.Type ?? "null",
                ChildNodeCount: children,
                MaxAstDepth: depth,
                MeaningfulStructure: structural,
                GrammarTierClassification: structural ? "STRUCTURAL_AST_MANAGED" : "PARSER_ONLY_MANAGED_FALLBACK",
                FallbackRationale: $"Native parse failed ({nativeResult.Status}). " +
                    $"Routed to {fallbackKind}: {children} structural nodes."
            );
        }

        // Generic fallback for all other languages
        return FallbackResult(languageId, nativeResult, sourceCode,
            "MANAGED_GENERIC_FALLBACK",
            "PARSER_ONLY_MANAGED_FALLBACK",
            $"Native parse failed ({nativeResult.Status}). " +
            $"ParseGeneric() used — produces flat translation_unit with 0 children.");
    }

    private static RouterResult FallbackResult(
        string langId, NativeParseResult nativeResult, string source,
        string fallbackKind, string classification, string rationale)
    {
        TreeSitterNode? managed = null;
        try { managed = TreeSitterNative.ParseManaged(langId, source); } catch { }
        int children = managed?.Children.Count ?? 0;

        return new RouterResult(
            LanguageId: langId,
            NativeResult: nativeResult,
            FallbackUsed: true,
            FallbackKind: fallbackKind,
            AstRoot: managed,
            RootNodeType: managed?.Type ?? "null",
            ChildNodeCount: children,
            MaxAstDepth: managed != null ? MaxDepth(managed, 0) : 0,
            MeaningfulStructure: children > 0,
            GrammarTierClassification: classification,
            FallbackRationale: rationale
        );
    }

    private static TreeSitterNode? ParseManagedStructural(string langId, string source)
    {
        try { return TreeSitterNative.ParseManaged(langId, source); }
        catch { return null; }
    }

    private static int MaxDepth(TreeSitterNode node, int depth)
    {
        if (node.Children.Count == 0) return depth;
        int max = depth;
        foreach (var c in node.Children)
            max = Math.Max(max, MaxDepth(c, depth + 1));
        return max;
    }
}
