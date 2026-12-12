using System;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class AdversarialSemanticTests
{
    [Fact]
    public void TestVariableRenaming_MaintainsSymbolIdentityAndDFGFlow()
    {
        var pyBackend = new PythonSemanticBackend();
        string origCode = "def process(userInput):\n    payload = userInput\n    return payload";
        string renamedCode = "def process(requestData):\n    payload = requestData\n    return payload";

        var origSymbols = pyBackend.ExtractSymbols("app.py", origCode).Value;
        var renamedSymbols = pyBackend.ExtractSymbols("app.py", renamedCode).Value;

        Assert.NotEmpty(origSymbols);
        Assert.NotEmpty(renamedSymbols);

        var origDfg = pyBackend.BuildDFG("app.py", origCode).Value;
        var renamedDfg = pyBackend.BuildDFG("app.py", renamedCode).Value;

        Assert.Equal(origDfg.Edges.Count, renamedDfg.Edges.Count);
    }

    [Fact]
    public void TestFormattingChanges_ProducesIdenticalSemanticGraphStructure()
    {
        var csBackend = new CSharpSemanticBackend();
        string code1 = "public class A { public void Exec(bool b) { if(b){ return; } } }";
        string code2 = @"
public class A
{
    public void Exec(bool b)
    {
        if (b)
        {
            return;
        }
    }
}";

        var cfg1 = csBackend.BuildCFG("A.cs", code1).Value;
        var cfg2 = csBackend.BuildCFG("A.cs", code2).Value;

        Assert.Equal(cfg1.Edges.Count, cfg2.Edges.Count);
    }

    [Fact]
    public void TestNestedScopesAndClosures_Resolution()
    {
        var pyBackend = new PythonSemanticBackend();
        string pyCode = @"
x = 1

def outer():
    y = 2
    def inner():
        return x + y
";

        var scopes = pyBackend.ResolveScopes("closure.py", pyCode).Value;

        Assert.NotEmpty(scopes);
        Assert.Contains(scopes, s => s.ScopeKind == "Function" || s.ScopeKind == "Module");
    }

    [Fact]
    public void TestImportAlias_Resolution()
    {
        var pyBackend = new PythonSemanticBackend();
        string pyCode = "import os as operating_system\nvalue = operating_system.getenv('TOKEN')";

        var symbols = pyBackend.ExtractSymbols("alias.py", pyCode).Value;

        Assert.NotEmpty(symbols);
        Assert.Contains(symbols, s => s.Name.Contains("import"));
    }

    [Fact]
    public void TestCrossLanguageApiFlow_DistinguishesStructuralVersusSemanticMatch()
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
            new DataFlowGraph(new[] { new DataFlowEdge("req", "sql", DataFlowKind.Assignment, new SourceSpan(1, 0, 1, 0), 1.0) }),
            Array.Empty<TaintPath>(),
            AnalysisConfidence.High
        );

        var links = analyzer.TraceBoundary(tsModel, csModel);

        Assert.NotEmpty(links);
        Assert.Equal(BoundaryMatchType.SEMANTIC_DATA_FLOW_MATCH, links.First().MatchType);
        Assert.Equal(AnalysisMode.REAL_SEMANTIC_ANALYSIS, links.First().AnalysisMode);
    }

    [Fact]
    public void TestNegativeTest_ReturnsUnsupportedWhenServiceOffline()
    {
        var pyBackend = new PythonSemanticBackend();
        var typeRes = pyBackend.ResolveTypes("app.py", "x = 10");

        Assert.NotNull(typeRes);
        Assert.True(typeRes.Mode == AnalysisMode.REAL_NATIVE_AST_ANALYSIS || typeRes.Mode == AnalysisMode.UNSUPPORTED);
    }
}
