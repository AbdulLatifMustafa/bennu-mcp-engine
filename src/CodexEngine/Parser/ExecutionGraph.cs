using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public enum ExecutionNodeKind
{
    CodeSymbol,
    Method,
    Service,
    MCPClient,
    MCPServer,
    MCPTool,
    Input,
    Output,
    SideEffect
}

public enum ExecutionRelationType
{
    CALLS,
    INVOKES,
    TRANSPORTS_TO,
    EXECUTES,
    RETURNS,
    CONSUMES,
    UPDATES,
    DEPENDS_ON
}

public record ExecutionRelation(
    string RelationId,
    ExecutionRelationType Type,
    string SourceNodeId,
    string TargetNodeId,
    string Provenance,
    RelationStatus Status,
    double Confidence,
    string ExecutionId
);

public class ExecutionGraph
{
    public EvidenceGraph InnerGraph { get; } = new();
    private readonly Dictionary<string, ExecutionRelation> _relations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ExecutionRelation>> _outgoing = new(StringComparer.Ordinal);

    public void AddNode(EngineeringEvidence node)
    {
        InnerGraph.AddEvidence(node);
    }

    public EngineeringEvidence? GetNode(string nodeId)
    {
        return InnerGraph.GetEvidence(nodeId);
    }

    public void AddRelation(ExecutionRelation relation)
    {
        if (relation == null) return;
        _relations[relation.RelationId] = relation;

        if (!_outgoing.TryGetValue(relation.SourceNodeId, out var list))
        {
            list = new List<ExecutionRelation>();
            _outgoing[relation.SourceNodeId] = list;
        }
        list.Add(relation);
    }

    public IReadOnlyCollection<ExecutionRelation> GetAllRelations() => _relations.Values;

    public IReadOnlyList<ExecutionRelation> GetOutgoing(string nodeId)
    {
        return _outgoing.TryGetValue(nodeId, out var list) ? list : Array.Empty<ExecutionRelation>();
    }
}
