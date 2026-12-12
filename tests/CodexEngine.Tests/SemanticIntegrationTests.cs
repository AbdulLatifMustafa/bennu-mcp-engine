using System;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class SemanticIntegrationTests
{
    [Fact]
    public void TestCSharp_RoslynSemanticBackend_SymbolAndScopeResolution()
    {
        var backend = new CSharpSemanticBackend();
        string code = @"
namespace App {
    public class OrderProcessor {
        public void ProcessOrder(int orderId) {
            int localStatus = 1;
        }
    }
}";

        var symbols = backend.ExtractSymbols("OrderProcessor.cs", code).Value;
        var scopes = backend.ResolveScopes("OrderProcessor.cs", code).Value;
        var types = backend.ResolveTypes("OrderProcessor.cs", code).Value;

        Assert.NotEmpty(symbols);
        Assert.Contains(symbols, s => s.Name == "OrderProcessor" && s.Kind == SymbolKind.Class);
        Assert.Contains(symbols, s => s.Name == "ProcessOrder" && s.Kind == SymbolKind.Method);
        Assert.NotEmpty(scopes);
        Assert.NotEmpty(types);
    }

    [Fact]
    public void TestCSharp_RoslynSemanticBackend_CFG_And_DFG()
    {
        var backend = new CSharpSemanticBackend();
        string code = @"
public class FlowDemo {
    public void Execute(bool flag) {
        int x = 10;
        if (flag) {
            x = 20;
        } else {
            x = 30;
        }
    }
}";

        var cfgResult = backend.BuildCFG("FlowDemo.cs", code);
        var dfgResult = backend.BuildDFG("FlowDemo.cs", code);

        Assert.Equal(AnalysisMode.REAL_COMPILER_ANALYSIS, cfgResult.Mode);
        Assert.Equal("Roslyn Statement AST Control Flow", cfgResult.SourceEngine);
        Assert.True(cfgResult.Value.Nodes.Count > 3);
        Assert.Contains(cfgResult.Value.Edges, e => e.EdgeLabel == "TrueBranch" || e.EdgeLabel == "FalseBranch" || e.EdgeLabel == "Sequential");
        Assert.NotEmpty(dfgResult.Value.Edges);
    }

    [Fact]
    public void TestPythonSemanticBackend_ASTAndScopeTree()
    {
        var backend = new PythonSemanticBackend();
        string pyCode = @"
globalValue = 100

def outer():
    localValue = 200
    def inner():
        nestedValue = 300
        return localValue + globalValue
";

        var parseRes = backend.Parse("nested.py", pyCode);
        var scopesRes = backend.ResolveScopes("nested.py", pyCode);

        Assert.NotNull(parseRes.Value);
        Assert.NotNull(scopesRes.Value);
        Assert.True(scopesRes.SourceEngine == "Python Indentation Scope Graph Builder" || scopesRes.SourceEngine == "Tree-sitter Python AST Scope Resolution" || scopesRes.SourceEngine == "None");
    }

    [Fact]
    public void TestCrossLanguageAnalyzer_BoundaryMapping()
    {
        var analyzer = new CrossLanguageAnalyzer();

        var tsModel = new UniversalSemanticModel(
            "frontend/api.ts",
            "typescript",
            new SyntaxRoot("", Array.Empty<TreeSitterNode>()),
            Array.Empty<UniversalSymbol>(),
            Array.Empty<UniversalReference>(),
            Array.Empty<UniversalScope>(),
            Array.Empty<UniversalType>(),
            new[] { new UniversalCall("global", "fetch", "fetch", new SourceSpan(1, 0, 1, 10), true) },
            new ControlFlowGraph("main", Array.Empty<ControlFlowNode>(), Array.Empty<ControlFlowEdge>()),
            new DataFlowGraph(Array.Empty<DataFlowEdge>()),
            Array.Empty<TaintPath>(),
            AnalysisConfidence.High
        );

        var csModel = new UniversalSemanticModel(
            "backend/UserController.cs",
            "csharp",
            new SyntaxRoot("", Array.Empty<TreeSitterNode>()),
            new[] { new UniversalSymbol("Create", "Create", SymbolKind.Method, "csharp", "UserController.cs", new SourceSpan(1, 0, 1, 10)) },
            Array.Empty<UniversalReference>(),
            Array.Empty<UniversalScope>(),
            Array.Empty<UniversalType>(),
            Array.Empty<UniversalCall>(),
            new ControlFlowGraph("main", Array.Empty<ControlFlowNode>(), Array.Empty<ControlFlowEdge>()),
            new DataFlowGraph(Array.Empty<DataFlowEdge>()),
            Array.Empty<TaintPath>(),
            AnalysisConfidence.High
        );

        var links = analyzer.TraceBoundary(tsModel, csModel);

        Assert.NotEmpty(links);
        Assert.Equal("HTTP_API_BOUNDARY", links.First().BoundaryType);
        Assert.Equal("frontend/api.ts", links.First().SourceFilePath);
        Assert.Equal("backend/UserController.cs", links.First().TargetFilePath);
    }
}
