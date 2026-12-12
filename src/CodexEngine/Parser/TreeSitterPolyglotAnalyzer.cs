using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodexEngine.Core;

namespace CodexEngine.Parser;

/// <summary>
/// Polyglot analysis result containing language identifier, AST root node, style patterns, and security findings.
/// </summary>
public record PolyglotResult(
    string Language,
    IReadOnlyList<string> StylePatterns,
    IReadOnlyList<SecurityFinding> SecurityFindings,
    TreeSitterNode? AstRootNode = null,
    string AnalysisMode = "DEGRADED_HEURISTIC_ANALYSIS",
    SemanticEnrichment? SemanticEnrichment = null,
    string DetectedIntent = "Unknown"
);

/// <summary>
/// Multi-language AST code analyzer utilizing extensible ILanguageAdapter registrations.
/// Explicitly exposes analysis mode (REAL_NATIVE_ANALYSIS or DEGRADED_HEURISTIC_ANALYSIS).
/// </summary>
public class TreeSitterPolyglotAnalyzer
{
    private readonly LanguageRegistry _registry;
    private readonly PolyglotLspAnalyzer? _lspAnalyzer;

    public TreeSitterPolyglotAnalyzer(RoslynCodeAnalyzer? roslynAnalyzer = null, PolyglotLspAnalyzer? lspAnalyzer = null)
    {
        _lspAnalyzer = lspAnalyzer;

        var fallback = new GenericLanguageAdapter();
        _registry = new LanguageRegistry(fallback);

        // ── Tier 1: Compiler-grade (Roslyn) + deep semantic backends ──────────
        var csBackend = new CSharpSemanticBackend();
        var pyBackend = new PythonSemanticBackend(lspAnalyzer);
        var tsBackend = new TypeScriptSemanticBackend(lspAnalyzer);
        var rsBackend = new RustSemanticBackend(lspAnalyzer);

        _registry.RegisterAdapter(new CSharpLanguageAdapter(csBackend));
        _registry.RegisterAdapter(new PythonLanguageAdapter(pyBackend));
        _registry.RegisterAdapter(new TypeScriptLanguageAdapter(tsBackend));
        _registry.RegisterAdapter(new RustLanguageAdapter(rsBackend));

        // ── Tier 2: Expert security adapters for all remaining 49 languages ───
        _registry.RegisterAdapter(new JavaExpertAdapter());
        _registry.RegisterAdapter(new PhpExpertAdapter());
        _registry.RegisterAdapter(new RubyExpertAdapter());
        _registry.RegisterAdapter(new HtmlExpertAdapter());
        _registry.RegisterAdapter(new SolidityExpertAdapter());
        _registry.RegisterAdapter(new GoExpertAdapter());
        _registry.RegisterAdapter(new KotlinExpertAdapter());
        _registry.RegisterAdapter(new SwiftExpertAdapter());
        _registry.RegisterAdapter(new CppExpertAdapter());
        _registry.RegisterAdapter(new CExpertAdapter());
        _registry.RegisterAdapter(new ScalaExpertAdapter());
        _registry.RegisterAdapter(new ShellExpertAdapter());
        _registry.RegisterAdapter(new SqlExpertAdapter());
        _registry.RegisterAdapter(new KotlinAdapter2());     // Groovy (JVM)
        _registry.RegisterAdapter(new DartExpertAdapter());
        _registry.RegisterAdapter(new LuaExpertAdapter());
        _registry.RegisterAdapter(new PerlExpertAdapter());
        _registry.RegisterAdapter(new ElixirExpertAdapter());
        _registry.RegisterAdapter(new ErlangExpertAdapter());
        _registry.RegisterAdapter(new HaskellExpertAdapter());
        _registry.RegisterAdapter(new OcamlExpertAdapter());
        _registry.RegisterAdapter(new FSharpExpertAdapter());
        _registry.RegisterAdapter(new ClojureExpertAdapter());
        _registry.RegisterAdapter(new LispExpertAdapter());
        _registry.RegisterAdapter(new JuliaExpertAdapter());
        _registry.RegisterAdapter(new RExpertAdapter());
        _registry.RegisterAdapter(new ZigExpertAdapter());
        _registry.RegisterAdapter(new ObjcExpertAdapter());
        _registry.RegisterAdapter(new PascalExpertAdapter());
        _registry.RegisterAdapter(new FortranExpertAdapter());
        _registry.RegisterAdapter(new PowerShellAdapter());
        _registry.RegisterAdapter(new VerilogExpertAdapter());
        _registry.RegisterAdapter(new VhdlExpertAdapter());
        _registry.RegisterAdapter(new WgslExpertAdapter());
        _registry.RegisterAdapter(new GlslExpertAdapter());
        _registry.RegisterAdapter(new CmakeExpertAdapter());
        _registry.RegisterAdapter(new DockerfileAdapter());
        _registry.RegisterAdapter(new GraphqlExpertAdapter());
        _registry.RegisterAdapter(new ProtobufExpertAdapter());
        _registry.RegisterAdapter(new VimExpertAdapter());
        _registry.RegisterAdapter(new ElmExpertAdapter());
        _registry.RegisterAdapter(new NixExpertAdapter());
        _registry.RegisterAdapter(new LatexExpertAdapter());
        _registry.RegisterAdapter(new YamlExpertAdapter());
        _registry.RegisterAdapter(new TomlExpertAdapter());
        _registry.RegisterAdapter(new JsonExpertAdapter());
        _registry.RegisterAdapter(new MarkdownExpertAdapter());
        _registry.RegisterAdapter(new CssExpertAdapter());
    }

    /// <summary>
    /// Exposes access to register custom adapters dynamically.
    /// </summary>
    public LanguageRegistry Registry => _registry;

    /// <summary>
    /// Analyzes source code dynamically using the resolved language adapter.
    /// </summary>
    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        if (string.IsNullOrWhiteSpace(codeContent))
        {
            string detectedLang = DetectLanguage(filePath);
            return new PolyglotResult(detectedLang, Array.Empty<string>(), Array.Empty<SecurityFinding>(), null, "DEGRADED_HEURISTIC_ANALYSIS");
        }

        var adapter = _registry.ResolveAdapter(filePath);
        var result = adapter.Analyze(filePath, codeContent);

        string mode;
        if (adapter.LanguageId == "csharp")
        {
            mode = "REAL_COMPILER_ANALYSIS";
        }
        else if (result.AstRootNode != null &&
                 (result.AstRootNode.Children.Count > 0 ||
                  (!result.AstRootNode.Type.Equals("translation_unit", StringComparison.OrdinalIgnoreCase) &&
                   !result.AstRootNode.Type.Equals("module", StringComparison.OrdinalIgnoreCase))))
        {
            mode = "REAL_NATIVE_AST_ANALYSIS";
        }
        else
        {
            mode = "DEGRADED_HEURISTIC_ANALYSIS";
        }

        // Generic LSP enrichment for all languages if LSP analyzer is available
        if (_lspAnalyzer != null)
        {
            try
            {
                var lspResult = Task.Run(() => _lspAnalyzer.AnalyzeAsync(filePath, codeContent, projectPath: null, CancellationToken.None)).GetAwaiter().GetResult();
                if (lspResult != null && !lspResult.FallbackUsed)
                {
                    var mergedStyle = new List<string>(result.StylePatterns);
                    mergedStyle.AddRange(lspResult.StylePatterns);
                    var mergedSecurity = new List<SecurityFinding>(result.SecurityFindings);
                    mergedSecurity.AddRange(lspResult.SecurityFindings);
                    result = result with
                    {
                        StylePatterns = mergedStyle.AsReadOnly(),
                        SecurityFindings = mergedSecurity.AsReadOnly()
                    };
                    mode = mode switch
                    {
                        "REAL_COMPILER_ANALYSIS" => "REAL_COMPILER_ANALYSIS",
                        _ => "REAL_NATIVE_AST_ANALYSIS_WITH_LSP"
                    };
                }
            }
            catch (Exception ex)
            {
                EngineLogStream.Log($"[Polyglot Core] LSP enrichment failed for '{Path.GetFileName(filePath)}': {ex.Message}");
            }
        }

        // Universal Semantic enrichment for any adapter that didn't provide its own
        if (result.SemanticEnrichment == null && result.AstRootNode != null)
        {
            try
            {
                var langId = DetectLanguage(filePath);
                var semantic = UniversalSemanticEngine.Analyze(result.AstRootNode, filePath, langId);

                // CFG-based call graph enrichment
                var cfg = AstToCfg.Build(result.AstRootNode);
                if (cfg.CallSites.Count > 0 && semantic.CallEdges.Count == 0)
                {
                    var enrichedCalls = new List<SemanticCallEdge>(semantic.CallEdges);
                    foreach (var cs in cfg.CallSites)
                        enrichedCalls.Add(new SemanticCallEdge("global", cs.CalleeName, cs.Line));
                    semantic = semantic with { CallEdges = enrichedCalls.AsReadOnly() };
                }

                result = result with { SemanticEnrichment = semantic };
            }
            catch
            {
            }
        }

        EngineLogStream.Log($"[Polyglot Core] Analyzed '{Path.GetFileName(filePath)}' under mode: {mode}");

        return result with { AnalysisMode = mode };
    }

    public static string DetectLanguage(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return "generic";

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        string fileName = Path.GetFileName(filePath);

        if (string.IsNullOrEmpty(ext))
        {
            return fileName.ToLowerInvariant() switch
            {
                "dockerfile" => "dockerfile",
                _ => "generic"
            };
        }

        return ext switch
        {
            ".cs" => "csharp",
            ".py" or ".pyw" or ".ipynb" => "python",
            ".ts" or ".tsx" => "typescript",
            ".js" or ".jsx" or ".mjs" or ".cjs" => "javascript",
            ".rs" => "rust",
            ".go" => "go",
            ".java" or ".jav" => "java",
            ".cpp" or ".cc" or ".cxx" or ".hpp" or ".hh" => "cpp",
            ".c" or ".h" => "c",
            ".m" or ".mm" => "objc",
            ".php" or ".phtml" => "php",
            ".rb" or ".rake" => "ruby",
            ".swift" => "swift",
            ".kt" or ".kts" => "kotlin",
            ".dart" => "dart",
            ".lua" => "lua",
            ".sh" or ".bash" or ".zsh" => "shell",
            ".hs" or ".lhs" => "haskell",
            ".ex" or ".exs" => "elixir",
            ".erl" or ".hrl" => "erlang",
            ".scala" or ".sc" => "scala",
            ".jl" => "julia",
            ".r" or ".R" => "r",
            ".zig" => "zig",
            ".sol" => "solidity",
            ".sql" => "sql",
            ".json" => "json",
            ".yaml" or ".yml" => "yaml",
            ".toml" => "toml",
            ".md" or ".markdown" => "markdown",
            ".vim" => "vim",
            ".clj" or ".cljs" => "clojure",
            ".lisp" or ".lsp" => "lisp",
            ".ml" or ".mli" => "ocaml",
            ".fs" or ".fsi" or ".fsx" => "fsharp",
            ".groovy" or ".gvy" => "groovy",
            ".pl" or ".pm" => "perl",
            ".proto" => "protobuf",
            ".v" or ".sv" => "verilog",
            ".vhd" or ".vhdl" => "vhdl",
            ".wgsl" => "wgsl",
            ".pas" or ".pp" => "pascal",
            ".f90" or ".f03" or ".f" => "fortran",
            ".ps1" or ".psm1" => "powershell",
            ".cmake" => "cmake",
            ".graphql" or ".gql" => "graphql",
            ".elm" => "elm",
            ".nix" => "nix",
            ".tex" => "latex",
            ".glsl" or ".vert" or ".frag" => "glsl",
            ".html" or ".htm" => "html",
            ".css" or ".scss" or ".less" => "css",
            _ => "generic"
        };
    }
}
