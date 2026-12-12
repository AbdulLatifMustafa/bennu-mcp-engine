using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodexEngine.Learning;

namespace CodexEngine.Parser;

// ══════════════════════════════════════════════════════════════════════════════
//  EXPERT LANGUAGE ADAPTERS — 40+ Languages
//  Each adapter routes its analysis to the ExpertSecurityAnalyzerRegistry
//  so every language gets deep, expert-level security scanning.
//  Design rationale: Single-responsibility adapter per language, registered
//  at startup. No GenericAdapter fallback needed for these languages.
// ══════════════════════════════════════════════════════════════════════════════

// ─── Shared base for all expert adapters ──────────────────────────────────────

/// <summary>
/// Base class for expert language adapters that delegate security analysis
/// to ExpertSecurityAnalyzerRegistry and style detection to TreeSitterEngine.
/// </summary>
public abstract class ExpertLanguageAdapterBase : ILanguageAdapter
{
    private readonly TreeSitterEngine _tsEngine = new();

    public abstract string LanguageId { get; }
    protected abstract string[] Extensions { get; }

    public bool CanHandle(string filePath)
    {
        string ext = Path.GetExtension(filePath ?? "").ToLowerInvariant();
        string name = Path.GetFileName(filePath ?? "").ToLowerInvariant();
        return Extensions.Contains(ext) || Extensions.Contains(name);
    }

    public PolyglotResult Analyze(string filePath, string codeContent)
    {
        // 1. TreeSitter AST for style patterns
        var tsResult = _tsEngine.Analyze(LanguageId, codeContent, filePath);

        // 2. Universal Semantic Engine — works on ANY language's AST
        SemanticEnrichment? semantic = null;
        if (tsResult.AstRootNode != null)
        {
            try
            {
                semantic = UniversalSemanticEngine.Analyze(tsResult.AstRootNode, filePath, LanguageId);

                // Build CFG for call graph enrichment
                var cfg = AstToCfg.Build(tsResult.AstRootNode);
                if (cfg.CallSites.Count > 0 && semantic.CallEdges.Count == 0)
                {
                    var enrichedCalls = new List<SemanticCallEdge>(semantic.CallEdges);
                    foreach (var cs in cfg.CallSites)
                        enrichedCalls.Add(new SemanticCallEdge("global", cs.CalleeName, cs.Line));
                    semantic = semantic with { CallEdges = enrichedCalls.AsReadOnly() };
                }
            }
            catch (Exception ex)
            {
                Core.EngineLogStream.Log($"[Semantic] Universal enrichment/CFG failed for {LanguageId}: {ex.Message}");
            }
        }

        // Text-based call detection: runs even when AST is null (e.g. grammar unavailable)
        if (semantic == null || semantic.CallEdges.Count == 0)
        {
            try
            {
                if (codeContent.Contains('('))
                {
                    var textCalls = new List<SemanticCallEdge>();
                    var lines = codeContent.Split('\n');

                    // Pre-compute comment/string regions per line to skip false positives
                    var stringRegions = new List<(int start, int end)>[lines.Length];
                    var lineCommentLines = new bool[lines.Length];
                    bool inBlockComment = false;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        stringRegions[i] = new List<(int start, int end)>();
                        string line = lines[i];
                        int ci = 0;
                        while (ci < line.Length)
                        {
                            // Block comment
                            if (!inBlockComment && ci + 1 < line.Length && line[ci] == '/' && line[ci + 1] == '*')
                            {
                                int start = ci;
                                ci += 2;
                                while (ci + 1 < line.Length && !(line[ci] == '*' && line[ci + 1] == '/'))
                                    ci++;
                                if (ci + 1 < line.Length)
                                {
                                    ci += 2;
                                    inBlockComment = false;
                                }
                                else
                                {
                                    ci = line.Length;
                                    inBlockComment = true;
                                }
                                stringRegions[i].Add((start, ci));
                                continue;
                            }
                            if (inBlockComment)
                            {
                                int blockStart = 0;
                                int scanStart = ci;
                                while (ci + 1 < line.Length && !(line[ci] == '*' && line[ci + 1] == '/'))
                                    ci++;
                                if (ci + 1 < line.Length) { ci += 2; inBlockComment = false; }
                                else { ci = line.Length; }
                                stringRegions[i].Add((blockStart, ci));
                                continue;
                            }
                            // Line comment
                            if (ci + 1 < line.Length && line[ci] == '/' && line[ci + 1] == '/')
                            {
                                lineCommentLines[i] = true;
                                break;
                            }
                            // String literal
                            if (line[ci] == '"' || line[ci] == '\'')
                            {
                                char quote = line[ci];
                                int sStart = ci;
                                ci++;
                                while (ci < line.Length && line[ci] != quote)
                                {
                                    if (line[ci] == '\\') ci++;
                                    ci++;
                                }
                                if (ci < line.Length) ci++;
                                stringRegions[i].Add((sStart, ci));
                                continue;
                            }
                            ci++;
                        }
                    }

                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i];
                        if (lineCommentLines[i]) continue;
                        int lineNum = i + 1;
                        int pos = 0;
                        while (pos < line.Length)
                        {
                            // Check if pos is inside a string/comment region
                            bool inRegion = false;
                            foreach (var r in stringRegions[i])
                            {
                                if (pos >= r.start && pos < r.end) { pos = r.end; inRegion = true; break; }
                            }
                            if (inRegion) continue;

                            while (pos < line.Length && !char.IsLetter(line[pos]) && line[pos] != '_')
                                pos++;
                            if (pos >= line.Length) break;
                            int start = pos;
                            while (pos < line.Length && (char.IsLetterOrDigit(line[pos]) || line[pos] == '_'))
                                pos++;
                            string ident = line.Substring(start, pos - start);
                            int wsEnd = pos;
                            while (wsEnd < line.Length && line[wsEnd] == ' ')
                                wsEnd++;
                            if (wsEnd < line.Length && line[wsEnd] == '(' && ident.Length < 80 && ident.Length > 0)
                            {
                                // Skip keywords (the identifier itself)
                                if (ident == "if" || ident == "for" || ident == "while" || ident == "switch" ||
                                    ident == "catch" || ident == "where" || ident == "guard" || ident == "return" ||
                                    ident == "throw" || ident == "await" || ident == "yield" || ident == "default" ||
                                    ident == "case" || ident == "defer")
                                    continue;

                                // Skip definition keywords (the word before the identifier)
                                string before = line.Substring(0, start).TrimEnd();
                                int lastWordStart = Math.Max(0, before.LastIndexOf(' ') + 1);
                                string lastWord = lastWordStart > 0 ? before.Substring(lastWordStart).Trim() : before;
                                if (lastWord == "func" || lastWord == "class" || lastWord == "struct" ||
                                    lastWord == "enum" || lastWord == "protocol" || lastWord == "extension" ||
                                    lastWord == "let" || lastWord == "var" || lastWord == "deinit" ||
                                    lastWord == "init" || lastWord == "subscript" || lastWord == "mutating" ||
                                    lastWord == "nonmutating" || lastWord == "convenience" || lastWord == "override" ||
                                    lastWord == "static" || lastWord == "class" || lastWord == "actor" ||
                                    lastWord == "indirect")
                                    continue;

                                textCalls.Add(new SemanticCallEdge("global", ident, lineNum));
                            }
                        }
                    }
                    if (textCalls.Count > 0)
                    {
                        var baseCalls = semantic?.CallEdges ?? Array.Empty<SemanticCallEdge>();
                        var mergedEdges = baseCalls.Concat(textCalls).ToList().AsReadOnly();
                        semantic = (semantic ?? new SemanticEnrichment(
                            Array.Empty<SemanticDeclaration>(),
                            Array.Empty<SemanticReference>(),
                            mergedEdges,
                            Array.Empty<SemanticScope>(),
                            0, 0, 0.0))
                            with { CallEdges = mergedEdges };
                    }
                }
            }
            catch (Exception ex)
            {
                Core.EngineLogStream.Log($"[Semantic] Text-based call detection failed for {LanguageId}: {ex.Message}");
            }
        }

        // 3. Universal queries (style + security) for all languages
        if (tsResult.AstRootNode != null)
        {
            var universalPatterns = UniversalQueryEngine.GenerateStylePatterns(tsResult.AstRootNode);
            var universalSecurity = UniversalQueryEngine.GenerateSecurityFindings(tsResult.AstRootNode, LanguageId, filePath);
            var allStyle = tsResult.StylePatterns.Concat(universalPatterns).Distinct().ToList();
            var allSec = tsResult.SecurityFindings.Concat(universalSecurity)
                .GroupBy(f => (f.RuleId, f.LineNumber)).Select(g => g.First()).ToList();

            // 4. Expert security analyzer for deep vulnerability detection
            var expert = ExpertSecurityAnalyzerRegistry.Resolve(LanguageId, filePath);
            var expertFinds = expert.Analyze(filePath, codeContent);
            var mergedSec = allSec.Concat(expertFinds)
                .GroupBy(f => (f.RuleId, f.LineNumber)).Select(g => g.First()).ToList();

            // 5. Intent classification
            var codeIntent = IntentClassifier.Classify(allStyle, mergedSec.Select(f => f.RuleId).ToList(), filePath);

            return new PolyglotResult(
                Language: LanguageId,
                StylePatterns: allStyle,
                SecurityFindings: mergedSec,
                AstRootNode: tsResult.AstRootNode,
                AnalysisMode: "EXPERT_SECURITY_ANALYSIS",
                SemanticEnrichment: semantic,
                DetectedIntent: codeIntent.ToString()
            );
        }

        // Fallback: no AST, return TreeSitter result directly
        return tsResult;
    }

    public IReadOnlyList<UniversalSymbol>   ExtractSymbols(string fp, string code) => Array.Empty<UniversalSymbol>();
    public IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string fp, string code) => Array.Empty<UniversalFlowNode>();
    public AnalysisCoverage GetCoverageLevel(string area) => AnalysisCoverage.Partial;

    public UniversalSemanticModel GetSemanticModel(string fp, string code)
    {
        try
        {
            var tsNode = TreeSitterNative.Parse(LanguageId, code);

            // Normalize the AST to verify grammar correctness
            try
            {
                var normalized = UniversalAstNormalizer.Normalize(tsNode, LanguageId);
                Core.EngineLogStream.Log($"[UniversalAstNormalizer] Normalized {LanguageId} AST. Root kind: {normalized.Kind}, Children: {normalized.Children.Count}");
            }
            catch (Exception ex)
            {
                Core.EngineLogStream.Log($"[UniversalAstNormalizer] Normalization failed: {ex.Message}");
            }

            var ast = UniversalTreeSitterAST.FromTreeSitterNode(LanguageId, LanguageId, tsNode);
            var extractor = new UniversalSemanticExtractor();
            return extractor.ExtractSemanticModel(ast, fp);
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"[ExpertLanguageAdapter] Failed to extract semantic model: {ex.Message}");
            var syntaxRootResult = new SemanticResult<SyntaxRoot>(
                new SyntaxRoot(code, Array.Empty<TreeSitterNode>()),
                AnalysisMode.HEURISTIC_ANALYSIS,
                "Fallback",
                0.0,
                "Failed",
                "Fallback",
                FilePath: fp
            );

            return new UniversalSemanticModel(
                fp,
                LanguageId,
                new SyntaxRoot(code, Array.Empty<TreeSitterNode>()),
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
}

// ══════════════════════════════════════════════════════════════════════════════
//  Concrete Expert Adapters — one per language
// ══════════════════════════════════════════════════════════════════════════════

public class JavaExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "java";       protected override string[] Extensions => new[]{".java",".jav"}; }
public class PhpExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "php";        protected override string[] Extensions => new[]{".php",".phtml"}; }
public class RubyExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "ruby";       protected override string[] Extensions => new[]{".rb",".rake"}; }
public class HtmlExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "html";       protected override string[] Extensions => new[]{".html",".htm"}; }
public class SolidityExpertAdapter: ExpertLanguageAdapterBase { public override string LanguageId => "solidity";   protected override string[] Extensions => new[]{".sol"}; }
public class GoExpertAdapter      : ExpertLanguageAdapterBase { public override string LanguageId => "go";         protected override string[] Extensions => new[]{".go"}; }
public class KotlinExpertAdapter  : ExpertLanguageAdapterBase { public override string LanguageId => "kotlin";     protected override string[] Extensions => new[]{".kt",".kts"}; }
public class SwiftExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "swift";      protected override string[] Extensions => new[]{".swift"}; }
public class CppExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "cpp";        protected override string[] Extensions => new[]{".cpp",".cc",".cxx",".hpp",".hh"}; }
public class CExpertAdapter       : ExpertLanguageAdapterBase { public override string LanguageId => "c";          protected override string[] Extensions => new[]{".c",".h"}; }
public class ScalaExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "scala";      protected override string[] Extensions => new[]{".scala",".sc"}; }
public class ShellExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "shell";      protected override string[] Extensions => new[]{".sh",".bash",".zsh"}; }
public class SqlExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "sql";        protected override string[] Extensions => new[]{".sql"}; }
public class KotlinAdapter2       : ExpertLanguageAdapterBase { public override string LanguageId => "groovy";     protected override string[] Extensions => new[]{".groovy",".gvy"}; }
public class DartExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "dart";       protected override string[] Extensions => new[]{".dart"}; }
public class LuaExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "lua";        protected override string[] Extensions => new[]{".lua"}; }
public class PerlExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "perl";       protected override string[] Extensions => new[]{".pl",".pm"}; }
public class ElixirExpertAdapter  : ExpertLanguageAdapterBase { public override string LanguageId => "elixir";    protected override string[] Extensions => new[]{".ex",".exs"}; }
public class ErlangExpertAdapter  : ExpertLanguageAdapterBase { public override string LanguageId => "erlang";    protected override string[] Extensions => new[]{".erl",".hrl"}; }
public class HaskellExpertAdapter : ExpertLanguageAdapterBase { public override string LanguageId => "haskell";   protected override string[] Extensions => new[]{".hs",".lhs"}; }
public class OcamlExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "ocaml";     protected override string[] Extensions => new[]{".ml",".mli"}; }
public class FSharpExpertAdapter  : ExpertLanguageAdapterBase { public override string LanguageId => "fsharp";    protected override string[] Extensions => new[]{".fs",".fsi",".fsx"}; }
public class ClojureExpertAdapter : ExpertLanguageAdapterBase { public override string LanguageId => "clojure";   protected override string[] Extensions => new[]{".clj",".cljs"}; }
public class LispExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "lisp";      protected override string[] Extensions => new[]{".lisp",".lsp"}; }
public class JuliaExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "julia";     protected override string[] Extensions => new[]{".jl"}; }
public class RExpertAdapter       : ExpertLanguageAdapterBase { public override string LanguageId => "r";         protected override string[] Extensions => new[]{".r",".R"}; }
public class ZigExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "zig";       protected override string[] Extensions => new[]{".zig"}; }
public class ObjcExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "objc";      protected override string[] Extensions => new[]{".m",".mm"}; }
public class PascalExpertAdapter  : ExpertLanguageAdapterBase { public override string LanguageId => "pascal";    protected override string[] Extensions => new[]{".pas",".pp"}; }
public class FortranExpertAdapter : ExpertLanguageAdapterBase { public override string LanguageId => "fortran";   protected override string[] Extensions => new[]{".f90",".f03",".f"}; }
public class PowerShellAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "powershell";protected override string[] Extensions => new[]{".ps1",".psm1"}; }
public class VerilogExpertAdapter : ExpertLanguageAdapterBase { public override string LanguageId => "verilog";   protected override string[] Extensions => new[]{".v",".sv"}; }
public class VhdlExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "vhdl";      protected override string[] Extensions => new[]{".vhd",".vhdl"}; }
public class WgslExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "wgsl";      protected override string[] Extensions => new[]{".wgsl"}; }
public class GlslExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "glsl";      protected override string[] Extensions => new[]{".glsl",".vert",".frag"}; }
public class CmakeExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "cmake";     protected override string[] Extensions => new[]{".cmake"}; }
public class DockerfileAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "dockerfile";protected override string[] Extensions => new[]{"dockerfile"}; }
public class GraphqlExpertAdapter : ExpertLanguageAdapterBase { public override string LanguageId => "graphql";   protected override string[] Extensions => new[]{".graphql",".gql"}; }
public class ProtobufExpertAdapter: ExpertLanguageAdapterBase { public override string LanguageId => "protobuf";  protected override string[] Extensions => new[]{".proto"}; }
public class VimExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "vim";       protected override string[] Extensions => new[]{".vim"}; }
public class ElmExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "elm";       protected override string[] Extensions => new[]{".elm"}; }
public class NixExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "nix";       protected override string[] Extensions => new[]{".nix"}; }
public class LatexExpertAdapter   : ExpertLanguageAdapterBase { public override string LanguageId => "latex";     protected override string[] Extensions => new[]{".tex"}; }
public class YamlExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "yaml";      protected override string[] Extensions => new[]{".yaml",".yml"}; }
public class TomlExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "toml";      protected override string[] Extensions => new[]{".toml"}; }
public class JsonExpertAdapter    : ExpertLanguageAdapterBase { public override string LanguageId => "json";      protected override string[] Extensions => new[]{".json"}; }
public class MarkdownExpertAdapter: ExpertLanguageAdapterBase { public override string LanguageId => "markdown";  protected override string[] Extensions => new[]{".md",".markdown"}; }
public class CssExpertAdapter     : ExpertLanguageAdapterBase { public override string LanguageId => "css";       protected override string[] Extensions => new[]{".css",".scss",".less"}; }
