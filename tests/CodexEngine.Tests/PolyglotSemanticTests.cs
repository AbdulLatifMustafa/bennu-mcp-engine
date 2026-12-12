using System;
using System.Collections.Generic;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class PolyglotSemanticTests
{
    [Fact]
    public void TestUniversalSemanticMapping_CSharpAndPythonSymbols()
    {
        // Arrange
        var csharpAdapter = new CSharpLanguageAdapter(new CSharpSemanticBackend());
        var pythonAdapter = new PythonLanguageAdapter(new PythonSemanticBackend());

        string csCode = "public class PaymentService { public void Pay() {} }";
        string pyCode = "def execute_payment(amount):\n    print(amount)";

        // Act
        var csSymbols = csharpAdapter.ExtractSymbols("PaymentService.cs", csCode);
        var pySymbols = pythonAdapter.ExtractSymbols("payment.py", pyCode);

        // Assert
        Assert.NotEmpty(csSymbols);
        Assert.Contains(csSymbols, s => s.Name == "PaymentService" && s.Kind == SymbolKind.Class);

        Assert.NotEmpty(pySymbols);
    }

    [Fact]
    public void TestControlFlowGraph_Abstractions()
    {
        // Arrange
        var nodes = new List<ControlFlowNode>
        {
            new ControlFlowNode("node1", FlowNodeKind.Entry, "app.py", new SourceSpan(1, 0, 1, 10), "Entry"),
            new ControlFlowNode("node2", FlowNodeKind.BranchCondition, "app.py", new SourceSpan(2, 0, 2, 20), "if x > 10:"),
            new ControlFlowNode("node3", FlowNodeKind.Exit, "app.py", new SourceSpan(3, 0, 3, 10), "Exit")
        };
        var edges = new List<ControlFlowEdge>
        {
            new ControlFlowEdge("node1", "node2", "Next"),
            new ControlFlowEdge("node2", "node3", "True")
        };

        // Act
        var cfg = new ControlFlowGraph("fn1", nodes, edges, AnalysisReality.Partial);

        // Assert
        Assert.Equal("fn1", cfg.FunctionId);
        Assert.Equal(3, cfg.Nodes.Count);
        Assert.Equal(2, cfg.Edges.Count);
        Assert.Equal(AnalysisReality.Partial, cfg.Reality);
    }

    [Fact]
    public void TestSecurityFinding_RealityCoverageMapping()
    {
        // Arrange
        var finding = new SecurityFinding(
            RuleId: "SEC001_HARDCODED_SECRET",
            Description: "Hardcoded key",
            LineNumber: 4,
            Severity: "High",
            Language: "python",
            FilePath: "app.py",
            Location: new SourceSpan(4, 0, 4, 30),
            AnalysisReality: AnalysisReality.Heuristic,
            Confidence: 0.85
        );

        // Assert
        Assert.Equal("SEC001_HARDCODED_SECRET", finding.RuleId);
        Assert.Equal(AnalysisReality.Heuristic, finding.AnalysisReality);
        Assert.Equal(0.85, finding.Confidence);
    }

    [Fact]
    public void TestCrossLanguageBoundary_HTTPTracing()
    {
        // Arrange
        var boundary = new CrossLanguageBoundary(
            BoundaryName: "HTTP/API Boundary",
            ProtocolContract: "REST/JSON",
            FrontendResolved: true,
            BackendResolved: true,
            EndToEndFlow: "Partial"
        );

        // Assert
        Assert.Equal("HTTP/API Boundary", boundary.BoundaryName);
        Assert.True(boundary.FrontendResolved);
        Assert.True(boundary.BackendResolved);
        Assert.Equal("Partial", boundary.EndToEndFlow);
    }
}

public record CrossLanguageBoundary(
    string BoundaryName,
    string ProtocolContract,
    bool FrontendResolved,
    bool BackendResolved,
    string EndToEndFlow
);
