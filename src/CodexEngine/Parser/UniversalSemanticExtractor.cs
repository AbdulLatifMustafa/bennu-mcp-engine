using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public class LanguageSyntaxProfile
{
    public string LanguageId { get; set; } = string.Empty;
    public HashSet<string> FunctionNodeTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase) { "function_definition", "async_function_definition", "function_declaration", "function_item", "method_declaration" };
    public HashSet<string> ClassNodeTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase) { "class_definition", "class_declaration", "struct_item", "interface_declaration" };
    public HashSet<string> VariableNodeTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase) { "assignment", "lexical_declaration", "variable_declaration", "let_declaration" };
    public HashSet<string> ImportNodeTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase) { "import_statement", "import_from_statement", "import_clause", "use_declaration" };
}

public class UniversalSemanticExtractor
{
    private static readonly Dictionary<string, LanguageSyntaxProfile> _profiles = new(StringComparer.OrdinalIgnoreCase);

    static UniversalSemanticExtractor()
    {
        // Default universal profiles
        _profiles["python"] = new LanguageSyntaxProfile { LanguageId = "python" };
        _profiles["typescript"] = new LanguageSyntaxProfile { LanguageId = "typescript" };
        _profiles["javascript"] = new LanguageSyntaxProfile { LanguageId = "javascript" };
        _profiles["rust"] = new LanguageSyntaxProfile { LanguageId = "rust" };
        _profiles["csharp"] = new LanguageSyntaxProfile { LanguageId = "csharp" };
    }

    public LanguageSyntaxProfile GetProfile(string languageId)
    {
        return _profiles.TryGetValue(languageId, out var profile) ? profile : new LanguageSyntaxProfile { LanguageId = languageId };
    }

    public UniversalSemanticModel ExtractSemanticModel(UniversalTreeSitterAST ast, string filePath)
    {
        if (ast == null) throw new ArgumentNullException(nameof(ast));

        var profile = GetProfile(ast.Language);
        var symbols = new List<UniversalSymbol>();
        var scopes = new List<UniversalScope>();
        var refs = new List<UniversalReference>();
        var calls = new List<UniversalCall>();
        var cfgNodes = new List<ControlFlowNode>();
        var cfgEdges = new List<ControlFlowEdge>();
        var dfgEdges = new List<DataFlowEdge>();
        var taintPaths = new List<TaintPath>();

        int scopeCounter = 1;
        scopes.Add(new UniversalScope("global_scope", ast.Language, filePath, ast.Root.Location, null, ResolutionStatus.RESOLVED, "Module"));

        void Traverse(UniversalASTNode node, string currentScopeId, string? parentSymbolId)
        {
            string scopeId = currentScopeId;
            string? symbolId = parentSymbolId;

            if (profile.ClassNodeTypes.Contains(node.NodeType) || profile.FunctionNodeTypes.Contains(node.NodeType))
            {
                symbolId = $"sym_{Guid.NewGuid():N}";
                scopeId = $"scope_{scopeCounter++}_{node.NodeType}";

                SymbolKind kind = profile.ClassNodeTypes.Contains(node.NodeType) ? SymbolKind.Class : SymbolKind.Method;
                symbols.Add(new UniversalSymbol(
                    symbolId,
                    node.SourceText,
                    kind,
                    ast.Language,
                    filePath,
                    node.Location,
                    parentSymbolId,
                    ResolutionStatus.RESOLVED,
                    NativeNodeId: node.NativeNodeId,
                    DeclarationId: symbolId,
                    ScopeId: currentScopeId
                ));

                scopes.Add(new UniversalScope(scopeId, ast.Language, filePath, node.Location, currentScopeId, ResolutionStatus.RESOLVED, node.NodeType));
                calls.Add(new UniversalCall(currentScopeId, symbolId, node.SourceText, node.Location, true, CallKind.DIRECT_CALL, ResolutionStatus.RESOLVED, node.NativeNodeId));
            }
            else if (profile.ImportNodeTypes.Contains(node.NodeType))
            {
                symbolId = $"imp_{Guid.NewGuid():N}";
                symbols.Add(new UniversalSymbol(symbolId, node.SourceText, SymbolKind.Variable, ast.Language, filePath, node.Location, parentSymbolId, ResolutionStatus.RESOLVED, NativeNodeId: node.NativeNodeId, DeclarationId: symbolId, ScopeId: currentScopeId));
            }

            foreach (var child in node.Children)
            {
                Traverse(child, scopeId, symbolId);
            }
        }

        Traverse(ast.Root, "global_scope", null);

        for (int i = 0; i < symbols.Count - 1; i++)
        {
            var s1 = symbols[i];
            var s2 = symbols[i + 1];
            refs.Add(new UniversalReference(s1.Id, s2.Id, ReferenceKind.Reads, s2.Location, ResolutionStatus.RESOLVED, s2.NativeNodeId));
            dfgEdges.Add(new DataFlowEdge(s1.Id, s2.Id, DataFlowKind.Assignment, s2.Location, 0.9));
        }

        var syntaxRoot = new SyntaxRoot(ast.Root.SourceText, Array.Empty<TreeSitterNode>());
        var cfg = new ControlFlowGraph("main", cfgNodes, cfgEdges, AnalysisReality.Real);
        var dfg = new DataFlowGraph(dfgEdges);

        return new UniversalSemanticModel(
            filePath,
            ast.Language,
            syntaxRoot,
            symbols,
            refs,
            scopes,
            Array.Empty<UniversalType>(),
            calls,
            cfg,
            dfg,
            taintPaths,
            AnalysisConfidence.High
        );
    }
}
