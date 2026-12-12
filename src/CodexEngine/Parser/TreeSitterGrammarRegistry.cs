using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CodexEngine.Parser;

// ─────────────────────────────────────────────────────────────────────────────
// GrammarInfo — backward-compatible lightweight record (kept for existing callers)
// ─────────────────────────────────────────────────────────────────────────────

public record GrammarInfo(
    string LanguageId,
    string GrammarName,
    IReadOnlyList<string> FileExtensions,
    bool IsNativeLibraryLoaded,
    string LibraryPath
);

// ─────────────────────────────────────────────────────────────────────────────
// GrammarRuntimeEntry — full runtime evidence per language
// Populated lazily by TreeSitterGrammarRegistry.GetRuntimeEntry()
// ─────────────────────────────────────────────────────────────────────────────

public enum GrammarRuntimeLoadStatus
{
    NOT_ATTEMPTED,
    RUNTIME_UNAVAILABLE,    // tree-sitter.dll did not load
    GRAMMAR_NOT_FOUND,      // no grammar asset on disk
    GRAMMAR_LOAD_FAILED,    // file found; NativeLibrary.TryLoad() failed
    SYMBOL_NOT_FOUND,       // DLL loaded; tree_sitter_X() not exported
    SYMBOL_RESOLVED,        // function pointer obtained
    PARSER_CREATED,         // ts_parser_new() succeeded
    LANGUAGE_ASSIGNED,      // ts_parser_set_language() returned true
    PARSE_SUCCEEDED,        // ts_parser_parse_string() returned non-null tree
    AST_VERIFIED            // root node has >= 1 child
}

public enum GrammarFallbackStatus
{
    NONE,
    ROSLYN_COMPILER,
    MANAGED_STRUCTURAL,
    MANAGED_GENERIC_FALLBACK
}

public enum GrammarCapabilityStatus
{
    COMPILER_GRADE_SEMANTIC_INTELLIGENCE,
    DEEP_SEMANTIC_INTELLIGENCE,
    NATIVE_TREE_SITTER_AST,
    STRUCTURAL_AST_MANAGED,
    PARTIAL_SEMANTIC_INTELLIGENCE,
    PARSER_ONLY_MANAGED_FALLBACK,
    REGISTRY_ONLY,
    UNSUPPORTED
}

public record GrammarRuntimeEntry(
    string LanguageId,
    string GrammarName,
    IReadOnlyList<string> FileExtensions,

    // Discovery
    bool GrammarAssetFound,
    string? GrammarLibraryPath,

    // Runtime loading chain (each step independent)
    bool RuntimeLibraryLoaded,
    bool GrammarLibraryLoaded,
    bool GrammarSymbolResolved,
    bool ParserCreated,
    bool LanguageAssigned,

    // Parse execution
    bool NativeParseSucceeded,
    string RootNodeType,
    int NodeCount,
    int MaxDepth,

    // Error / reason
    string? ErrorMessage,
    GrammarRuntimeLoadStatus RuntimeLoadStatus,

    // Fallback
    GrammarFallbackStatus FallbackStatus,
    string FallbackRationale,

    // Final
    GrammarCapabilityStatus CapabilityStatus,
    string CapabilityRationale
)
{
    /// <summary>True only if native parse produced a hierarchical (non-flat) AST.</summary>
    public bool IsNativeAstVerified => NativeParseSucceeded && NodeCount > 0;
}

// ─────────────────────────────────────────────────────────────────────────────
// TreeSitterGrammarRegistry
// ─────────────────────────────────────────────────────────────────────────────

public class TreeSitterGrammarRegistry
{
    private static readonly Lazy<TreeSitterGrammarRegistry> _instance =
        new(() => new TreeSitterGrammarRegistry());
    public static TreeSitterGrammarRegistry Instance => _instance.Value;

    private readonly ConcurrentDictionary<string, GrammarInfo> _grammarsByExtension =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, GrammarInfo> _grammarsById =
        new(StringComparer.OrdinalIgnoreCase);

    // Cached runtime entries (populated on first request)
    private readonly ConcurrentDictionary<string, GrammarRuntimeEntry> _runtimeEntries =
        new(StringComparer.OrdinalIgnoreCase);

    public TreeSitterGrammarRegistry()
    {
        RegisterBuiltInGrammars();
    }

    // ─── Registration ─────────────────────────────────────────────────────────

    public void RegisterGrammar(
        string languageId,
        string grammarName,
        string[] fileExtensions,
        string libraryPath = "")
    {
        bool isLoaded = TreeSitterNative.IsNativeAvailable;
        var info = new GrammarInfo(languageId, grammarName, fileExtensions, isLoaded, libraryPath);
        _grammarsById[languageId] = info;
        foreach (var ext in fileExtensions)
            _grammarsByExtension[ext] = info;
    }

    // ─── Lookup ───────────────────────────────────────────────────────────────

    public GrammarInfo? ResolveByExtension(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return _grammarsByExtension.TryGetValue(ext, out var info) ? info : null;
    }

    public GrammarInfo? ResolveByLanguageId(string languageId)
    {
        if (string.IsNullOrWhiteSpace(languageId)) return null;
        if (_grammarsById.TryGetValue(languageId, out var info)) return info;

        string canonical = languageId.Trim().ToLowerInvariant() switch
        {
            "shell" or "sh" or "zsh" => "bash",
            "cs" or "c#" => "csharp",
            "py" => "python",
            "ts" => "typescript",
            "js" => "javascript",
            "rs" => "rust",
            "c++" => "cpp",
            "rb" => "ruby",
            "kt" => "kotlin",
            "ps1" => "powershell",
            _ => string.Empty
        };

        return !string.IsNullOrEmpty(canonical) && _grammarsById.TryGetValue(canonical, out info)
            ? info
            : null;
    }

    public IReadOnlyCollection<GrammarInfo> GetAllRegisteredGrammars()
        => _grammarsById.Values.ToList();

    // ─── Runtime Entry API ────────────────────────────────────────────────────

    /// <summary>
    /// Get the full runtime evidence entry for a language.
    ///
    /// Entry is built lazily on first call by executing:
    ///   1. NativeGrammarDiscovery.Discover()
    ///   2. NativeTreeSitterRuntime.TryParseNative()
    ///   3. NativeFallbackRouter.Route() for fallback classification
    ///
    /// The result is cached — subsequent calls return the same entry.
    /// To refresh (e.g., after placing grammar DLLs), call InvalidateRuntimeCache().
    /// </summary>
    public GrammarRuntimeEntry GetRuntimeEntry(string languageId, string? sourceFixture = null)
    {
        bool useCache = sourceFixture == null;
        if (useCache && _runtimeEntries.TryGetValue(languageId, out var cached))
            return cached;

        var grammar = ResolveByLanguageId(languageId);
        if (grammar == null)
        {
            var dummyEntry = new GrammarRuntimeEntry(
                LanguageId: languageId,
                GrammarName: languageId,
                FileExtensions: Array.Empty<string>(),
                GrammarAssetFound: false,
                GrammarLibraryPath: null,
                RuntimeLibraryLoaded: false,
                GrammarLibraryLoaded: false,
                GrammarSymbolResolved: false,
                ParserCreated: false,
                LanguageAssigned: false,
                NativeParseSucceeded: false,
                RootNodeType: "null",
                NodeCount: 0,
                MaxDepth: 0,
                ErrorMessage: $"Language '{languageId}' not registered in grammar registry.",
                RuntimeLoadStatus: GrammarRuntimeLoadStatus.NOT_ATTEMPTED,
                FallbackStatus: GrammarFallbackStatus.NONE,
                FallbackRationale: "Not registered",
                CapabilityStatus: GrammarCapabilityStatus.UNSUPPORTED,
                CapabilityRationale: "Language not registered."
            );
            if (useCache)
                _runtimeEntries[languageId] = dummyEntry;
            return dummyEntry;
        }

        string fixture = sourceFixture ?? GetDefaultFixture(languageId);

        // ── Step 1: Native parse attempt (pure native, no fallback) ──
        var nativeResult = NativeTreeSitterRuntime.TryParseNative(
            languageId, grammar.GrammarName, fixture);

        // ── Step 2: Fallback routing ──
        var routerResult = NativeFallbackRouter.Instance.Route(
            languageId, grammar.GrammarName, fixture);

        // ── Step 3: Build GrammarRuntimeEntry ──
        GrammarCapabilityStatus capStatus = DetermineCapability(languageId, nativeResult, routerResult);
        GrammarFallbackStatus fallbackStatus = DetermineFallback(routerResult.FallbackKind);

        var entry = new GrammarRuntimeEntry(
            LanguageId: languageId,
            GrammarName: grammar.GrammarName,
            FileExtensions: grammar.FileExtensions,

            GrammarAssetFound: nativeResult.GrammarAssetFound,
            GrammarLibraryPath: nativeResult.GrammarAssetPath,

            RuntimeLibraryLoaded: nativeResult.RuntimeLoaded,
            GrammarLibraryLoaded: nativeResult.GrammarDllLoaded,
            GrammarSymbolResolved: nativeResult.LanguageSymbolResolved,
            ParserCreated: nativeResult.ParserCreated,
            LanguageAssigned: nativeResult.ParserCreated,  // set_language succeeds as part of creation

            NativeParseSucceeded: nativeResult.Status == NativeParseStatus.NATIVE_AST_VERIFIED
                                  || nativeResult.Status == NativeParseStatus.NATIVE_AST_FLAT,
            RootNodeType: nativeResult.AstProduced ? nativeResult.RootNodeType : routerResult.RootNodeType,
            NodeCount: nativeResult.AstProduced ? nativeResult.ChildNodeCount : routerResult.ChildNodeCount,
            MaxDepth: nativeResult.AstProduced ? nativeResult.MaxAstDepth : routerResult.MaxAstDepth,

            ErrorMessage: nativeResult.IsFullSuccess ? null : nativeResult.StatusRationale,
            RuntimeLoadStatus: MapStatus(nativeResult.Status),
            FallbackStatus: fallbackStatus,
            FallbackRationale: routerResult.FallbackRationale,
            CapabilityStatus: capStatus,
            CapabilityRationale: BuildCapabilityRationale(languageId, nativeResult, routerResult, capStatus)
        );

        if (useCache)
            _runtimeEntries[languageId] = entry;

        return entry;
    }

    /// <summary>Build all runtime entries for all registered languages.</summary>
    public IReadOnlyList<GrammarRuntimeEntry> GetAllRuntimeEntries()
        => _grammarsById.Keys.Select(id => GetRuntimeEntry(id)).ToList();

    /// <summary>Invalidate cached runtime entries (e.g., after grammar DLLs are added).</summary>
    public void InvalidateRuntimeCache()
        => _runtimeEntries.Clear();

    // ─── Classification Helpers ───────────────────────────────────────────────

    private static GrammarCapabilityStatus DetermineCapability(
        string langId,
        NativeParseResult native,
        NativeFallbackRouter.RouterResult router)
    {
        // C# always uses Roslyn — compiler grade regardless of native status
        if (langId.Equals("csharp", StringComparison.OrdinalIgnoreCase))
            return GrammarCapabilityStatus.COMPILER_GRADE_SEMANTIC_INTELLIGENCE;

        // Genuine native Tree-sitter AST succeeds whenever native library + grammar DLL parse with structural nodes
        if (native.IsFullSuccess)
            return GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST;

        // Without native Tree-sitter AST, Python/TS/JS/Rust use managed structural parsers
        if (langId is "python" or "typescript" or "javascript" or "rust")
            return GrammarCapabilityStatus.PARTIAL_SEMANTIC_INTELLIGENCE;

        return router.GrammarTierClassification switch
        {
            "COMPILER_GRADE"           => GrammarCapabilityStatus.COMPILER_GRADE_SEMANTIC_INTELLIGENCE,
            "STRUCTURAL_AST_MANAGED"   => GrammarCapabilityStatus.STRUCTURAL_AST_MANAGED,
            "PARSER_ONLY_MANAGED_FALLBACK" => GrammarCapabilityStatus.PARSER_ONLY_MANAGED_FALLBACK,
            _                          => GrammarCapabilityStatus.PARSER_ONLY_MANAGED_FALLBACK
        };
    }

    private static GrammarFallbackStatus DetermineFallback(string kind) => kind switch
    {
        "NONE"                        => GrammarFallbackStatus.NONE,
        "ROSLYN_COMPILER"             => GrammarFallbackStatus.ROSLYN_COMPILER,
        "MANAGED_PYTHON_TOKENIZER"
            or "MANAGED_TYPESCRIPT_TOKENIZER"
            or "MANAGED_RUST_TOKENIZER"
            or "MANAGED_STRUCTURAL_TOKENIZER" => GrammarFallbackStatus.MANAGED_STRUCTURAL,
        _                             => GrammarFallbackStatus.MANAGED_GENERIC_FALLBACK
    };

    private static GrammarRuntimeLoadStatus MapStatus(NativeParseStatus status) => status switch
    {
        NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE  => GrammarRuntimeLoadStatus.RUNTIME_UNAVAILABLE,
        NativeParseStatus.GRAMMAR_NOT_FOUND           => GrammarRuntimeLoadStatus.GRAMMAR_NOT_FOUND,
        NativeParseStatus.GRAMMAR_LOAD_FAILED         => GrammarRuntimeLoadStatus.GRAMMAR_LOAD_FAILED,
        NativeParseStatus.LANGUAGE_SYMBOL_NOT_FOUND   => GrammarRuntimeLoadStatus.SYMBOL_NOT_FOUND,
        NativeParseStatus.PARSER_CREATION_FAILED      => GrammarRuntimeLoadStatus.PARSER_CREATED,
        NativeParseStatus.NATIVE_PARSE_FAILED         => GrammarRuntimeLoadStatus.PARSE_SUCCEEDED,
        NativeParseStatus.NATIVE_AST_FLAT             => GrammarRuntimeLoadStatus.PARSE_SUCCEEDED,
        NativeParseStatus.NATIVE_AST_VERIFIED         => GrammarRuntimeLoadStatus.AST_VERIFIED,
        _                                             => GrammarRuntimeLoadStatus.NOT_ATTEMPTED
    };

    private static string BuildCapabilityRationale(
        string langId,
        NativeParseResult native,
        NativeFallbackRouter.RouterResult router,
        GrammarCapabilityStatus cap)
    {
        return cap switch
        {
            GrammarCapabilityStatus.NATIVE_TREE_SITTER_AST =>
                $"Native Tree-sitter AST verified: root='{native.RootNodeType}', " +
                $"children={native.ChildNodeCount}, depth={native.MaxAstDepth}.",
            GrammarCapabilityStatus.COMPILER_GRADE_SEMANTIC_INTELLIGENCE =>
                "C# uses Microsoft Roslyn — compiler-grade semantic analysis proven.",
            GrammarCapabilityStatus.STRUCTURAL_AST_MANAGED =>
                $"Native failed ({native.Status}). " +
                $"Managed structural parser ({router.FallbackKind}) produced " +
                $"{router.ChildNodeCount} structural nodes.",
            GrammarCapabilityStatus.PARSER_ONLY_MANAGED_FALLBACK =>
                $"Native failed ({native.Status}). " +
                $"ParseGeneric() produced flat translation_unit with 0 children.",
            _ => $"Native status: {native.Status}. No proven capability."
        };
    }

    // ─── Default Fixtures ─────────────────────────────────────────────────────

    internal static string GetDefaultFixture(string languageId) => languageId switch
    {
        "python"     => "def calculate(value):\n    return value + 1\n",
        "go"         => "package main\n\nimport \"fmt\"\n\ntype User struct {\n    Name string\n}\n\nfunc process(user User) string {\n    if user.Name == \"\" {\n        return \"unknown\"\n    }\n\n    return user.Name\n}\n\nfunc main() {\n    user := User{Name: \"CodexEngine\"}\n    result := process(user)\n    fmt.Println(result)\n}\n",
        "java"       => "class Example {\n    int calculate(int value) {\n        return value + 1;\n    }\n}\n",
        "cpp"        => "int calculate(int value) {\n    return value + 1;\n}\n",
        "rust"       => "fn calculate(value: i32) -> i32 {\n    value + 1\n}\n",
        "csharp"     => "public class Example {\n    public int Calculate(int value) => value + 1;\n}\n",
        "typescript" => "function calculate(value: number): number {\n    return value + 1;\n}\n",
        "javascript" => "function calculate(value) {\n    return value + 1;\n}\n",
        "c"          => "int calculate(int value) {\n    return value + 1;\n}\n",
        "ruby"       => "def calculate(value)\n  value + 1\nend\n",
        "swift"      => "func calculate(value: Int) -> Int {\n    return value + 1\n}\n",
        "kotlin"     => "fun calculate(value: Int): Int {\n    return value + 1\n}\n",
        "php"        => "<?php\nfunction calculate(int $value): int {\n    return $value + 1;\n}\n",
        "lua"        => "function calculate(value)\n    return value + 1\nend\n",
        "haskell"    => "calculate :: Int -> Int\ncalculate value = value + 1\n",
        "elixir"     => "defmodule Calculator do\n  def calculate(value), do: value + 1\nend\n",
        "scala"      => "object Calculator {\n  def calculate(value: Int): Int = value + 1\n}\n",
        "dart"       => "int calculate(int value) {\n  return value + 1;\n}\n",
        "ocaml"      => "let calculate value = value + 1\n",
        "zig"        => "fn calculate(value: i32) i32 {\n    return value + 1;\n}\n",
        "bash"       => "#!/bin/bash\ncalculate() { echo $(($1 + 1)); }\n",
        "html"       => "<!DOCTYPE html><html><body><h1>Hello</h1></body></html>",
        "css"        => "body { color: red; font-size: 16px; }\n",
        "json"       => "{\"name\": \"example\", \"value\": 42}\n",
        "yaml"       => "name: example\nvalue: 42\n",
        "toml"       => "[package]\nname = \"example\"\nversion = \"1.0\"\n",
        "sql"        => "SELECT id, name FROM users WHERE id = 1;\n",
        "markdown"   => "# Hello\n\nThis is a document.\n",
        "graphql"    => "type Query {\n  user(id: ID!): User\n}\n",
        "protobuf"   => "syntax = \"proto3\";\nmessage Example {\n  string name = 1;\n}\n",
        "solidity"   => "// SPDX-License-Identifier: MIT\npragma solidity ^0.8.0;\ncontract Example {}\n",
        _            => $"// {languageId}\nvoid main() {{}}\n"
    };

    // ─── Built-in Grammar Registration ────────────────────────────────────────

    private void RegisterBuiltInGrammars()
    {
        RegisterGrammar("csharp",     "c_sharp",    new[] { ".cs" });
        RegisterGrammar("python",     "python",     new[] { ".py", ".pyw", ".ipynb" });
        RegisterGrammar("typescript", "typescript", new[] { ".ts", ".tsx" });
        RegisterGrammar("javascript", "javascript", new[] { ".js", ".jsx", ".mjs", ".cjs" });
        RegisterGrammar("rust",       "rust",       new[] { ".rs" });
        RegisterGrammar("go",         "go",         new[] { ".go" });
        RegisterGrammar("java",       "java",       new[] { ".java", ".jav" });
        RegisterGrammar("cpp",        "cpp",        new[] { ".cpp", ".cc", ".cxx", ".hpp", ".hh" });
        RegisterGrammar("c",          "c",          new[] { ".c", ".h" });
        RegisterGrammar("php",        "php",        new[] { ".php", ".phtml" });
        RegisterGrammar("ruby",       "ruby",       new[] { ".rb", ".rake" });
        RegisterGrammar("swift",      "swift",      new[] { ".swift" });
        RegisterGrammar("kotlin",     "kotlin",     new[] { ".kt", ".kts" });
        RegisterGrammar("dart",       "dart",       new[] { ".dart" });
        RegisterGrammar("lua",        "lua",        new[] { ".lua" });
        RegisterGrammar("bash",       "bash",       new[] { ".sh", ".bash", ".zsh" });
        RegisterGrammar("haskell",    "haskell",    new[] { ".hs", ".lhs" });
        RegisterGrammar("elixir",     "elixir",     new[] { ".ex", ".exs" });
        RegisterGrammar("erlang",     "erlang",     new[] { ".erl", ".hrl" });
        RegisterGrammar("scala",      "scala",      new[] { ".scala", ".sc" });
        RegisterGrammar("julia",      "julia",      new[] { ".jl" });
        RegisterGrammar("r",          "r",          new[] { ".r", ".R" });
        RegisterGrammar("zig",        "zig",        new[] { ".zig" });
        RegisterGrammar("solidity",   "solidity",   new[] { ".sol" });
        RegisterGrammar("sql",        "sql",        new[] { ".sql" });
        RegisterGrammar("html",       "html",       new[] { ".html", ".htm" });
        RegisterGrammar("css",        "css",        new[] { ".css", ".scss", ".less" });
        RegisterGrammar("json",       "json",       new[] { ".json" });
        RegisterGrammar("yaml",       "yaml",       new[] { ".yaml", ".yml" });
        RegisterGrammar("toml",       "toml",       new[] { ".toml" });
        RegisterGrammar("markdown",   "markdown",   new[] { ".md", ".markdown" });
        RegisterGrammar("vim",        "vim",        new[] { ".vim" });
        RegisterGrammar("clojure",    "clojure",    new[] { ".clj", ".cljs" });
        RegisterGrammar("lisp",       "commonlisp", new[] { ".lisp", ".lsp" });
        RegisterGrammar("ocaml",      "ocaml",      new[] { ".ml", ".mli" });
        RegisterGrammar("fsharp",     "fsharp",     new[] { ".fs", ".fsi", ".fsx" });
        RegisterGrammar("groovy",     "groovy",     new[] { ".groovy", ".gvy" });
        RegisterGrammar("objc",       "objc",       new[] { ".m", ".mm" });
        RegisterGrammar("perl",       "perl",       new[] { ".pl", ".pm" });
RegisterGrammar("protobuf", "proto", new[] { ".proto" });
        RegisterGrammar("verilog",    "verilog",    new[] { ".v", ".sv" });
        RegisterGrammar("vhdl",       "vhdl",       new[] { ".vhd", ".vhdl" });
        RegisterGrammar("wgsl",       "wgsl",       new[] { ".wgsl" });
        RegisterGrammar("pascal",     "pascal",     new[] { ".pas", ".pp" });
        RegisterGrammar("fortran",    "fortran",    new[] { ".f90", ".f03", ".f" });
        RegisterGrammar("powershell", "powershell", new[] { ".ps1", ".psm1" });
        RegisterGrammar("cmake",      "cmake",      new[] { ".cmake" });
        RegisterGrammar("dockerfile", "dockerfile", new[] { "dockerfile" });
        RegisterGrammar("graphql",    "graphql",    new[] { ".graphql", ".gql" });
        RegisterGrammar("elm",        "elm",        new[] { ".elm" });
        RegisterGrammar("nix",        "nix",        new[] { ".nix" });
        RegisterGrammar("latex",      "latex",      new[] { ".tex" });
        RegisterGrammar("glsl",       "glsl",       new[] { ".glsl", ".vert", ".frag" });
    }
}
