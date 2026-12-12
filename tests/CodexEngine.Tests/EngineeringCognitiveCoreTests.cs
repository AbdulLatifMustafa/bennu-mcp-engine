using System;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class EngineeringCognitiveCoreTests
{
    [Fact]
    public void CrossFileCall_IsNotMarkedResolved_WithoutBinding()
    {
        var graph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);
        
        // Caller in file1.py calls "foo" which exists in file2.py
        var call = new CallEvidence("ev_call_1", "file1.py", span, "TypeScript Observer", ResolutionStatus.RESOLVED, 0.95, "caller_1", "foo", 0);
        graph.AddEvidence(call);
        
        var hypothesis = new EngineeringHypothesisEngine();
        string status = hypothesis.EvaluateCallHypothesis(graph, "caller_1", "foo", out double conf, out _);

        // Without binding relation registered, it must be UNPROVEN with low confidence
        Assert.Equal("UNPROVEN", status);
        Assert.True(conf <= 0.3);
    }

    [Fact]
    public void TreeSitterAST_DoesNotProveSemanticResolution()
    {
        var core = new EngineeringCognitiveCore();
        var verdict = core.AnalyzeCode("go", "main.go", "package main\nfunc main() {\n  println(\"Hello\")\n}");

        // Parser is PROVEN but SymbolResolution remains PARTIAL, never automatically promoted to PROVEN (Compiler-Grade)
        Assert.Equal("PROVEN", verdict.Capabilities.Parser);
        Assert.Equal("PARTIAL", verdict.Capabilities.SymbolResolution);
    }

    [Fact]
    public void TaintFlow_IsMitigated_BySanitizer()
    {
        var constraints = new ConstraintEngine();
        constraints.RegisterSanitizer("sanitize");

        var causal = new CausalReasoningEngine(constraints);
        var graph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);

        // Path: source -> sanitizer_call -> sink
        var source = new TaintEvidence("ev_source", "main.py", span, "SourceDetector", ResolutionStatus.RESOLVED, 0.95, "http_req", "node1", "http_param");
        var sanitizeCall = new CallEvidence("ev_sanitize", "main.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "node1", "sanitize", 1);
        var sink = new CallEvidence("ev_sink", "main.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "ev_sanitize", "eval", 1);

        graph.AddEvidence(source);
        graph.AddEvidence(sanitizeCall);
        graph.AddEvidence(sink);

        graph.AddRelation(new EvidenceRelation("rel_1", RelationType.FlowsTo, "ev_source", "ev_sanitize", "DFG", RelationStatus.PROVEN, 0.95));
        graph.AddRelation(new EvidenceRelation("rel_2", RelationType.FlowsTo, "ev_sanitize", "ev_sink", "DFG", RelationStatus.PROVEN, 0.95));

        string result = causal.AnalyzePath(graph, "ev_source", "ev_sink", out _);
        
        // Must detect that the path is mitigated by "sanitize"
        Assert.Equal("TAINT_FLOW_MITIGATED", result);
    }

    [Fact]
    public void SafeData_DoesNotProduceFalseTaint()
    {
        var constraints = new ConstraintEngine();
        constraints.RegisterConstant("SAFE_VAR");

        // Validate that safe constants/variables do not flow taint
        bool flows = constraints.ValidateTaintFlow("SAFE_VAR");
        Assert.False(flows);
    }

    [Fact]
    public void Confidence_DropsToZero_WhenRequiredCapabilityIsUnsupported()
    {
        var graph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);

        // Call in file1.py calls target in file2.py (cross-file target)
        var call = new CallEvidence("ev_call_1", "file1.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "caller_1", "foo", 0);
        var targetDecl = new DeclarationEvidence("ev_decl_1", "file2.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "foo", SymbolKind.Method);

        graph.AddEvidence(call);
        graph.AddEvidence(targetDecl);

        // BindsTo relation
        var rel = new EvidenceRelation("rel_bind", RelationType.BindsTo, "ev_call_1", "ev_decl_1", "Binder", RelationStatus.PROVEN, 0.95);
        graph.AddRelation(rel);

        var hypothesis = new EngineeringHypothesisEngine();
        hypothesis.EvaluateCallHypothesis(graph, "caller_1", "foo", out double conf, out _);

        // Since it's cross-file and CrossFile validity factor is 0.0 (no cross-file index proven), confidence drops to 0.0
        Assert.Equal(0.0, conf);
    }

    [Fact]
    public void ContradictoryEvidence_PreventsConfirmedVerdict()
    {
        var graph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);

        var call = new CallEvidence("ev_call_1", "file1.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "caller_1", "foo", 0);
        var targetDecl = new DeclarationEvidence("ev_decl_1", "file1.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "foo", SymbolKind.Method);

        graph.AddEvidence(call);
        graph.AddEvidence(targetDecl);

        // Relation is marked as CONTRADICTED
        var rel = new EvidenceRelation("rel_bind", RelationType.BindsTo, "ev_call_1", "ev_decl_1", "Binder", RelationStatus.CONTRADICTED, 0.95);
        graph.AddRelation(rel);

        var hypothesis = new EngineeringHypothesisEngine();
        string status = hypothesis.EvaluateCallHypothesis(graph, "caller_1", "foo", out double conf, out _);

        Assert.Equal("CONTRADICTED", status);
        Assert.Equal(0.0, conf);
    }

    [Fact]
    public void IncrementalUpdate_InvalidatesOnlyAffectedEvidence()
    {
        var knowledgeGraph = new EngineeringKnowledgeGraph();
        var span = new SourceSpan(1, 0, 1, 10);

        var ev1 = new DeclarationEvidence("ev_f1", "file1.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "foo", SymbolKind.Method);
        var ev2 = new DeclarationEvidence("ev_f2", "file2.py", span, "AST", ResolutionStatus.RESOLVED, 0.95, "bar", SymbolKind.Method);

        knowledgeGraph.RegisterEvidence("file1.py", ev1);
        knowledgeGraph.RegisterEvidence("file2.py", ev2);

        // Invalidate file1.py
        knowledgeGraph.InvalidateFile("file1.py");

        Assert.Null(knowledgeGraph.EvidenceGraph.GetEvidence("ev_f1")); // Invalidated!
        Assert.NotNull(knowledgeGraph.EvidenceGraph.GetEvidence("ev_f2")); // Remains!
    }

    [Fact]
    public void KnowledgeGraph_PreservesProvenance()
    {
        var knowledgeGraph = new EngineeringKnowledgeGraph();
        var span = new SourceSpan(1, 0, 1, 10);

        var ev = new DeclarationEvidence("ev_1", "file.py", span, "Roslyn CSharpCompilation", ResolutionStatus.RESOLVED, 1.0, "main", SymbolKind.Method);
        knowledgeGraph.RegisterEvidence("file.py", ev);

        var retrieved = knowledgeGraph.EvidenceGraph.GetEvidence("ev_1");
        Assert.NotNull(retrieved);
        Assert.Equal("Roslyn CSharpCompilation", retrieved.Provenance);
    }
}
