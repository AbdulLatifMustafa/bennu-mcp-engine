using System;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class EvidenceGraphTests
{
    [Fact]
    public void UnknownEvidence_IsPreserved()
    {
        var graph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);
        var ev = new DeclarationEvidence("ev_dec_1", "file.py", span, "Native AST", ResolutionStatus.RESOLVED, 0.95, "x", SymbolKind.Variable);

        graph.AddEvidence(ev);
        var retrieved = graph.GetEvidence("ev_dec_1");

        Assert.NotNull(retrieved);
        Assert.Equal("ev_dec_1", retrieved.EvidenceId);
        Assert.Equal(EngineeringEvidenceType.Declaration, retrieved.Type);
    }

    [Fact]
    public void Relation_RequiresExistingEvidence()
    {
        var graph = new EvidenceGraph();
        var relation = new EvidenceRelation("rel_1", RelationType.BindsTo, "non_existent_1", "non_existent_2", "Static Binder", RelationStatus.PROVEN, 1.0);

        // Must throw ArgumentException because endpoints do not exist in the graph
        Assert.Throws<ArgumentException>(() => graph.AddRelation(relation));
    }

    [Fact]
    public void DuplicateEvidence_IsHandledDeterministically()
    {
        var graph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);
        var ev1 = new DeclarationEvidence("ev_dup", "file.py", span, "Native AST", ResolutionStatus.RESOLVED, 0.8, "x", SymbolKind.Variable);
        var ev2 = new DeclarationEvidence("ev_dup", "file.py", span, "Roslyn Binding", ResolutionStatus.RESOLVED, 1.0, "x", SymbolKind.Variable);

        graph.AddEvidence(ev1);
        graph.AddEvidence(ev2); // Overwrites ev1 deterministically

        var retrieved = (DeclarationEvidence)graph.GetEvidence("ev_dup")!;
        Assert.Equal("Roslyn Binding", retrieved.Provenance);
        Assert.Equal(1.0, retrieved.Confidence);
    }

    [Fact]
    public void Provenance_IsNeverLost()
    {
        var graph = new EvidenceGraph();
        var span = new SourceSpan(2, 4, 2, 15);
        var ev = new CallEvidence("ev_call_1", "app.js", span, "TypeScript Tokenizer", ResolutionStatus.RESOLVED, 0.9, "caller_1", "target_func", 2);

        graph.AddEvidence(ev);
        var retrieved = (CallEvidence)graph.GetEvidence("ev_call_1")!;

        Assert.Equal("TypeScript Tokenizer", retrieved.Provenance);
        Assert.Equal("target_func", retrieved.CalleeName);
    }

    [Fact]
    public void UnknownSymbol_IsNeverFabricated()
    {
        var graph = new EvidenceGraph();

        // Querying for nonexistent evidence must return null, never fabricate a dummy one
        var retrieved = graph.GetEvidence("non_existent_id");
        Assert.Null(retrieved);
    }
}
