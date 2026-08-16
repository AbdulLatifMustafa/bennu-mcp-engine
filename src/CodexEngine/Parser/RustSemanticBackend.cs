using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CodexEngine.Parser;

public class RustSemanticBackend : ILanguageSemanticBackend
{
    private readonly PolyglotLspAnalyzer? _lspAnalyzer;

    public RustSemanticBackend(PolyglotLspAnalyzer? lspAnalyzer = null)
    {
        _lspAnalyzer = lspAnalyzer;
    }

    public string LanguageId => "rust";

    public SemanticResult<SyntaxRoot> Parse(string filePath, string codeContent)
    {
        var ast = RustAstParser.Parse(codeContent, filePath);
        var rawNodes = ConvertToTreeSitterNodes(ast);

        return new SemanticResult<SyntaxRoot>(
            new SyntaxRoot(codeContent, rawNodes),
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Rich Structural AST Parser",
            1.0,
            "Parsed",
            "RustAstParser Engine",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<UniversalSymbol>> ExtractSymbols(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        return new SemanticResult<IReadOnlyList<UniversalSymbol>>(
            engine.Symbols,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Lexical Scope Symbol Extractor",
            0.95,
            "Extracted",
            "Scope-Bound Declaration Registry",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<UniversalScope>> ResolveScopes(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        return new SemanticResult<IReadOnlyList<UniversalScope>>(
            engine.Scopes,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Module & Impl Scope Graph Builder",
            0.95,
            "Resolved",
            "Hierarchical Scope Frame Graph",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<UniversalType>> ResolveTypes(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        return new SemanticResult<IReadOnlyList<UniversalType>>(
            engine.Types,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Struct, Enum & Trait Type Resolver",
            0.85,
            "Inferred",
            "AST Type Extractor",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<UniversalReference>> ResolveReferences(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        return new SemanticResult<IReadOnlyList<UniversalReference>>(
            engine.References,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Lexical Reference Binding Engine",
            0.90,
            "Resolved",
            "Scope Chain Reference Resolution",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<UniversalCall>> ResolveCalls(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        return new SemanticResult<IReadOnlyList<UniversalCall>>(
            engine.Calls,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust AST Call Site Resolver",
            0.90,
            "Resolved",
            "Invocation Scope Binder",
            FilePath: filePath
        );
    }

    public SemanticResult<ControlFlowGraph> BuildCFG(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        var nodes = new List<ControlFlowNode>
        {
            new ControlFlowNode("entry", FlowNodeKind.Entry, filePath, new SourceSpan(1, 0, 1, 0), "Entry", "entry")
        };
        nodes.AddRange(engine.CFGNodes);
        nodes.Add(new ControlFlowNode("exit", FlowNodeKind.Exit, filePath, new SourceSpan(1000, 0, 1000, 0), "Exit", "exit"));

        var edges = new List<ControlFlowEdge>(engine.CFGEdges);
        if (nodes.Count > 2)
        {
            edges.Add(new ControlFlowEdge("entry", nodes[1].Id, "Sequential"));
            edges.Add(new ControlFlowEdge(nodes[^2].Id, "exit", "Return"));
        }
        else
        {
            edges.Add(new ControlFlowEdge("entry", "exit", "Return"));
        }

        return new SemanticResult<ControlFlowGraph>(
            new ControlFlowGraph("rs_fn", nodes, edges, AnalysisReality.Real),
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Branching & Unsafe AST CFG Builder",
            0.90,
            "Constructed",
            "Control Flow Graph",
            FilePath: filePath
        );
    }

    public SemanticResult<DataFlowGraph> BuildDFG(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        return new SemanticResult<DataFlowGraph>(
            new DataFlowGraph(engine.DFGEdges),
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Def-Use Assignment DFG Engine",
            0.90,
            "Constructed",
            "Symbol Identity Data Flow Graph",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<TaintPath>> PerformTaintAnalysis(string filePath, string codeContent)
    {
        var engine = BuildLexicalEngine(filePath, codeContent);
        var sources = new[] { "input", "arg", "untrusted", "user" };
        var sinks = new[] { "exec", "eval", "sink", "command", "process", "unsafe" };
        engine.AnalyzeTaintPaths(sources, sinks);

        return new SemanticResult<IReadOnlyList<TaintPath>>(
            engine.TaintPaths,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Def-Use Intraprocedural Taint Engine",
            0.85,
            "Analyzed",
            "DataFlow Taint Tracker",
            FilePath: filePath
        );
    }

    public SemanticResult<IReadOnlyList<SecurityFinding>> RunSecurityAnalysis(string filePath, string codeContent)
    {
        var analyzer = new RustSecurityAnalyzer();
        var findings = analyzer.Analyze(filePath, codeContent);

        return new SemanticResult<IReadOnlyList<SecurityFinding>>(
            findings,
            AnalysisMode.HEURISTIC_ANALYSIS,
            "Rust Security Analyzer",
            0.8,
            "Scanned",
            "AST Security Rule Engine",
            FilePath: filePath
        );
    }

    public SemanticResult<UniversalSemanticModel> GetFullSemanticModel(string filePath, string codeContent)
    {
        var parse = Parse(filePath, codeContent).Value;
        var symbols = ExtractSymbols(filePath, codeContent).Value;
        var scopes = ResolveScopes(filePath, codeContent).Value;
        var types = ResolveTypes(filePath, codeContent).Value;
        var refs = ResolveReferences(filePath, codeContent).Value;
        var calls = ResolveCalls(filePath, codeContent).Value;
        var cfg = BuildCFG(filePath, codeContent).Value;
        var dfg = BuildDFG(filePath, codeContent).Value;
        var taints = PerformTaintAnalysis(filePath, codeContent).Value;

        var model = new UniversalSemanticModel(
            filePath,
            "rust",
            parse,
            symbols,
            refs,
            scopes,
            types,
            calls,
            cfg,
            dfg,
            taints,
            AnalysisConfidence.High
        );

        return new SemanticResult<UniversalSemanticModel>(
            model,
            AnalysisMode.REAL_NATIVE_AST_ANALYSIS,
            "Rust Native Lexical Semantic Backend",
            0.90,
            "Resolved",
            "RustAstParser & Lexical Engine",
            FilePath: filePath
        );
    }

    private static LexicalSemanticEngine BuildLexicalEngine(string filePath, string codeContent)
    {
        var ast = RustAstParser.Parse(codeContent, filePath);
        var engine = new LexicalSemanticEngine("rust", filePath);

        void Traverse(RichAstNode node)
        {
            var span = new SourceSpan(node.StartLine, node.StartColumn, node.EndLine, node.EndColumn);

            switch (node.Kind)
            {
                case RichAstNodeKind.FunctionDef:
                case RichAstNodeKind.AsyncFunctionDef:
                    engine.DeclareSymbol(node.Name, SymbolKind.Method, filePath, span, typeAnnotation: node.TypeAnnotation, nativeNodeId: "function_item");
                    engine.PushScope("Function", filePath, span);
                    foreach (var child in node.Children)
                    {
                        if (child.Kind == RichAstNodeKind.Parameter)
                        {
                            engine.DeclareSymbol(child.Name, SymbolKind.Parameter, filePath, new SourceSpan(child.StartLine, child.StartColumn, child.EndLine, child.EndColumn), typeAnnotation: child.TypeAnnotation);
                        }
                    }
                    break;

                case RichAstNodeKind.StructDef:
                    engine.DeclareSymbol(node.Name, SymbolKind.Struct, filePath, span, nativeNodeId: "struct_item");
                    engine.PushScope("Struct", filePath, span);
                    break;

                case RichAstNodeKind.EnumDef:
                    engine.DeclareSymbol(node.Name, SymbolKind.Class, filePath, span, nativeNodeId: "enum_item");
                    engine.PushScope("Enum", filePath, span);
                    break;

                case RichAstNodeKind.TraitDef:
                    engine.DeclareSymbol(node.Name, SymbolKind.Interface, filePath, span, nativeNodeId: "trait_item");
                    engine.PushScope("Trait", filePath, span);
                    break;

                case RichAstNodeKind.ImportStatement:
                    engine.DeclareSymbol(node.Name, SymbolKind.Variable, filePath, span, nativeNodeId: "use_declaration");
                    break;

                case RichAstNodeKind.Assignment:
                    var lhsSym = engine.DeclareSymbol(node.Name, SymbolKind.Variable, filePath, span, typeAnnotation: node.TypeAnnotation, nativeNodeId: "let_declaration");
                    foreach (var child in node.Children)
                    {
                        if (child.Kind == RichAstNodeKind.Identifier)
                        {
                            var refObj = engine.ResolveReference(child.Name, filePath, new SourceSpan(child.StartLine, child.StartColumn, child.EndLine, child.EndColumn));
                            if (refObj != null && refObj.ResolutionStatus == ResolutionStatus.RESOLVED)
                            {
                                engine.RecordDataFlow(refObj.ToSymbolId, lhsSym.Id, span);
                            }
                        }
                        else if (child.Kind == RichAstNodeKind.Call)
                        {
                            engine.RecordCall(lhsSym.Id, child.Name, filePath, new SourceSpan(child.StartLine, child.StartColumn, child.EndLine, child.EndColumn));
                        }
                    }
                    break;

                case RichAstNodeKind.UnsafeBlock:
                    // Treat unsafe block as a call to 'unsafe' so taint analysis can detect it as a sink
                    engine.RecordCall("global", "unsafe", filePath, span);
                    engine.RecordControlFlowBranch(filePath, span, "UnsafeBlock", node.RawText);
                    break;

                case RichAstNodeKind.Call:
                    engine.RecordCall("global", node.Name, filePath, span);
                    break;
            }

            foreach (var child in node.Children)
            {
                Traverse(child);
            }

            if (node.Kind is RichAstNodeKind.FunctionDef or RichAstNodeKind.AsyncFunctionDef or RichAstNodeKind.StructDef or RichAstNodeKind.EnumDef or RichAstNodeKind.TraitDef)
            {
                engine.PopScope();
            }
        }

        Traverse(ast);
        return engine;
    }

    private static IReadOnlyList<TreeSitterNode> ConvertToTreeSitterNodes(RichAstNode root)
    {
        var list = new List<TreeSitterNode>();
        foreach (var child in root.Children)
        {
            string typeName = child.Kind switch
            {
                RichAstNodeKind.FunctionDef => "function_item",
                RichAstNodeKind.AsyncFunctionDef => "tokio_attribute",
                RichAstNodeKind.StructDef => "struct_item",
                RichAstNodeKind.EnumDef => "enum_item",
                RichAstNodeKind.TraitDef => "trait_item",
                RichAstNodeKind.ImportStatement => "use_declaration",
                RichAstNodeKind.Assignment => "let_declaration",
                RichAstNodeKind.UnsafeBlock => "unsafe_block",
                _ => "statement"
            };

            var grandChildren = ConvertToTreeSitterNodes(child);
            list.Add(new TreeSitterNode(typeName, child.Name, child.StartLine, child.StartColumn, child.EndLine, child.EndColumn, grandChildren));
        }
        return list;
    }
}
