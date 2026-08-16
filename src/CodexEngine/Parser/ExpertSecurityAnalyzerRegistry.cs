using System;
using System.Collections.Generic;
using System.IO;

namespace CodexEngine.Parser;

/// <summary>
/// Central registry that maps every language (and file extension) to its dedicated
/// expert security analyzer. Resolves by languageId first, then falls back to
/// extension-based lookup, then falls back to the generic expert analyzer.
/// Design rationale: Single-responsibility registry enables adding new language
/// analyzers without touching any existing code — open/closed principle.
/// </summary>
public static class ExpertSecurityAnalyzerRegistry
{
    // ── Pre-instantiated analyzers (stateless — safe to share) ────────────────
    private static readonly JavaSecurityAnalyzer           _java    = new();
    private static readonly PhpSecurityAnalyzer            _php     = new();
    private static readonly RubySecurityAnalyzer           _ruby    = new();
    private static readonly PythonExpertSecurityAnalyzer   _python  = new();
    private static readonly JavaScriptExpertSecurityAnalyzer _js    = new();
    private static readonly HtmlSecurityAnalyzer           _html    = new();
    private static readonly SoliditySecurityAnalyzer       _sol     = new();
    private static readonly GoSecurityAnalyzer             _go      = new();
    private static readonly KotlinSecurityAnalyzer         _kotlin  = new();
    private static readonly SwiftSecurityAnalyzer          _swift   = new();
    private static readonly CppSecurityAnalyzer            _cpp     = new();
    private static readonly ScalaSecurityAnalyzer          _scala   = new();
    private static readonly ShellSecurityAnalyzer          _shell   = new();
    private static readonly SqlSecurityAnalyzer            _sql     = new();
    private static readonly RustSecurityAnalyzer           _rust    = new();
    private static readonly GenericExpertSecurityAnalyzer  _generic = new();

    // ── Language-ID → Analyzer mapping ───────────────────────────────────────
    private static readonly Dictionary<string, SecurityAnalyzer> _byLanguageId =
        new(StringComparer.OrdinalIgnoreCase)
    {
        // Primary languages with dedicated expert analyzers
        ["java"]        = _java,
        ["php"]         = _php,
        ["ruby"]        = _ruby,
        ["python"]      = _python,
        ["javascript"]  = _js,
        ["typescript"]  = _js,    // same attack surface as JS
        ["html"]        = _html,
        ["solidity"]    = _sol,
        ["go"]          = _go,
        ["kotlin"]      = _kotlin,
        ["swift"]       = _swift,
        ["cpp"]         = _cpp,
        ["c"]           = _cpp,   // C is a strict subset of C++ attack surface
        ["scala"]       = _scala,
        ["shell"]       = _shell,
        ["bash"]        = _shell,
        ["sql"]         = _sql,
        ["rust"]        = _rust,
        ["groovy"]      = _java,      // Groovy runs on JVM — same SQL/deserialization surface
        ["fsharp"]      = _generic,
        ["dart"]        = _generic,
        ["lua"]         = _generic,
        ["perl"]        = _generic,
        ["elixir"]      = _generic,
        ["erlang"]      = _generic,
        ["haskell"]     = _generic,
        ["ocaml"]       = _generic,
        ["clojure"]     = _generic,
        ["lisp"]        = _generic,
        ["julia"]       = _generic,
        ["r"]           = _generic,
        ["zig"]         = _generic,
        ["powershell"]  = _generic,
        ["objc"]        = _cpp,       // Objective-C: buffer overflow / string issues like C
        ["pascal"]      = _generic,
        ["fortran"]     = _generic,
        ["verilog"]     = _generic,
        ["vhdl"]        = _generic,
        ["wgsl"]        = _generic,
        ["glsl"]        = _generic,
        ["cmake"]       = _generic,
        ["dockerfile"]  = _generic,
        ["graphql"]     = _generic,
        ["protobuf"]    = _generic,
        ["elm"]         = _generic,
        ["nix"]         = _generic,
        ["latex"]       = _generic,
        ["vim"]         = _generic,
        ["yaml"]        = _generic,
        ["toml"]        = _generic,
        ["json"]        = _generic,
        ["markdown"]    = _generic,
        ["css"]         = _generic,
        ["generic"]     = _generic,
    };

    // ── Extension → Language ID mapping (for filePath-based resolution) ───────
    private static readonly Dictionary<string, string> _extToLang =
        new(StringComparer.OrdinalIgnoreCase)
    {
        [".java"] = "java",    [".jav"]  = "java",
        [".php"]  = "php",     [".phtml"]= "php",
        [".rb"]   = "ruby",    [".rake"] = "ruby",
        [".py"]   = "python",  [".pyw"]  = "python",
        [".js"]   = "javascript", [".jsx"] = "javascript",
        [".mjs"]  = "javascript", [".cjs"] = "javascript",
        [".ts"]   = "typescript",  [".tsx"] = "typescript",
        [".html"] = "html",    [".htm"]  = "html",
        [".sol"]  = "solidity",
        [".go"]   = "go",
        [".kt"]   = "kotlin",  [".kts"]  = "kotlin",
        [".swift"]= "swift",
        [".cpp"]  = "cpp",     [".cc"]   = "cpp",   [".cxx"] = "cpp",
        [".c"]    = "c",       [".h"]    = "cpp",   [".hpp"] = "cpp",
        [".scala"]= "scala",   [".sc"]   = "scala",
        [".sh"]   = "shell",   [".bash"] = "shell", [".zsh"] = "shell",
        [".sql"]  = "sql",
        [".rs"]   = "rust",
        [".groovy"]= "groovy", [".gvy"]  = "groovy",
        [".fs"]   = "fsharp",  [".fsi"]  = "fsharp", [".fsx"]= "fsharp",
        [".dart"] = "dart",
        [".lua"]  = "lua",
        [".pl"]   = "perl",    [".pm"]   = "perl",
        [".ex"]   = "elixir",  [".exs"]  = "elixir",
        [".erl"]  = "erlang",  [".hrl"]  = "erlang",
        [".hs"]   = "haskell", [".lhs"]  = "haskell",
        [".ml"]   = "ocaml",   [".mli"]  = "ocaml",
        [".clj"]  = "clojure", [".cljs"] = "clojure",
        [".lisp"] = "lisp",    [".lsp"]  = "lisp",
        [".jl"]   = "julia",
        [".r"]    = "r",
        [".zig"]  = "zig",
        [".ps1"]  = "powershell", [".psm1"]= "powershell",
        [".m"]    = "objc",    [".mm"]   = "objc",
        [".pas"]  = "pascal",  [".pp"]   = "pascal",
        [".f90"]  = "fortran", [".f03"]  = "fortran", [".f"]= "fortran",
        [".v"]    = "verilog", [".sv"]   = "verilog",
        [".vhd"]  = "vhdl",    [".vhdl"] = "vhdl",
        [".wgsl"] = "wgsl",
        [".glsl"] = "glsl",    [".vert"] = "glsl", [".frag"]= "glsl",
        [".cmake"]= "cmake",
        [".graphql"]= "graphql", [".gql"]= "graphql",
        [".proto"]= "protobuf",
        [".elm"]  = "elm",
        [".nix"]  = "nix",
        [".tex"]  = "latex",
        [".vim"]  = "vim",
        [".yaml"] = "yaml",    [".yml"]  = "yaml",
        [".toml"] = "toml",
        [".json"] = "json",
        [".md"]   = "markdown", [".markdown"]= "markdown",
        [".css"]  = "css",     [".scss"] = "css",  [".less"]= "css",
    };

    /// <summary>
    /// Resolves the best expert security analyzer for a given language ID and file path.
    /// Resolution order: languageId → file extension → dockerfile name → generic.
    /// Never returns null — always falls back to generic analyzer.
    /// </summary>
    public static SecurityAnalyzer Resolve(string languageId, string filePath)
    {
        // 1. Direct language-id lookup
        if (!string.IsNullOrWhiteSpace(languageId) &&
            _byLanguageId.TryGetValue(languageId, out var byId))
            return byId;

        // 2. Extension-based lookup
        string ext = Path.GetExtension(filePath ?? "").ToLowerInvariant();
        if (!string.IsNullOrEmpty(ext) &&
            _extToLang.TryGetValue(ext, out string? mappedLang) &&
            _byLanguageId.TryGetValue(mappedLang, out var byExt))
            return byExt;

        // 3. Dockerfile special case (no extension)
        if (Path.GetFileName(filePath ?? "").Equals("Dockerfile", StringComparison.OrdinalIgnoreCase))
            return _generic;

        // 4. Universal fallback
        return _generic;
    }

    /// <summary>Returns all registered language IDs in alphabetical order.</summary>
    public static IReadOnlyList<string> RegisteredLanguages
        => new List<string>(_byLanguageId.Keys).OrderBy(k => k).ToList();
}
