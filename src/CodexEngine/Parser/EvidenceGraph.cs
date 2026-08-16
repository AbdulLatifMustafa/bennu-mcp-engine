using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public enum RelationType
{
    BindsTo,
    FlowsTo,
    Calls,
    Declares,
    ChildOf,
    TypeAsserts
}

public enum RelationStatus
{
    PROVEN,
    PARTIAL,
    UNPROVEN,
    CONTRADICTED
}

public record EvidenceRelation(
    string RelationId,
    RelationType Type,
    string SourceEvidenceId,
    string TargetEvidenceId,
    string Provenance,
    RelationStatus Status,
    double Confidence
);

public class EvidenceGraph
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, EngineeringEvidence> _evidences = new(StringComparer.Ordinal);
    private readonly Dictionary<string, EvidenceRelation> _relations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<EvidenceRelation>> _outgoingRelations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<EvidenceRelation>> _incomingRelations = new(StringComparer.Ordinal);

    public void AddEvidence(EngineeringEvidence evidence)
    {
        if (evidence == null) return;
        lock (_syncRoot)
        {
            _evidences[evidence.EvidenceId] = evidence;
        }
    }

    public EngineeringEvidence? GetEvidence(string evidenceId)
    {
        lock (_syncRoot)
        {
            return _evidences.TryGetValue(evidenceId, out var ev) ? ev : null;
        }
    }

    public void AddRelation(EvidenceRelation relation)
    {
        if (relation == null) return;

        lock (_syncRoot)
        {
            // Relation requires existing evidence nodes to exist!
            if (!_evidences.ContainsKey(relation.SourceEvidenceId) || !_evidences.ContainsKey(relation.TargetEvidenceId))
            {
                throw new ArgumentException($"Relation requires both source ({relation.SourceEvidenceId}) and target ({relation.TargetEvidenceId}) evidence nodes to exist in the graph.");
            }

            _relations[relation.RelationId] = relation;

            if (!_outgoingRelations.TryGetValue(relation.SourceEvidenceId, out var outgoing))
            {
                outgoing = new List<EvidenceRelation>();
                _outgoingRelations[relation.SourceEvidenceId] = outgoing;
            }
            outgoing.Add(relation);

            if (!_incomingRelations.TryGetValue(relation.TargetEvidenceId, out var incoming))
            {
                incoming = new List<EvidenceRelation>();
                _incomingRelations[relation.TargetEvidenceId] = incoming;
            }
            incoming.Add(relation);
        }
    }

    public IReadOnlyCollection<EngineeringEvidence> GetAllEvidences()
    {
        lock (_syncRoot)
        {
            return _evidences.Values.ToList();
        }
    }

    public IReadOnlyCollection<EvidenceRelation> GetAllRelations()
    {
        lock (_syncRoot)
        {
            return _relations.Values.ToList();
        }
    }

    public IReadOnlyList<EvidenceRelation> GetOutgoing(string evidenceId)
    {
        lock (_syncRoot)
        {
            return _outgoingRelations.TryGetValue(evidenceId, out var list) ? list.ToList() : Array.Empty<EvidenceRelation>();
        }
    }

    public IReadOnlyList<EvidenceRelation> GetIncoming(string evidenceId)
    {
        lock (_syncRoot)
        {
            return _incomingRelations.TryGetValue(evidenceId, out var list) ? list.ToList() : Array.Empty<EvidenceRelation>();
        }
    }

    public void RemoveEvidence(string evidenceId)
    {
        lock (_syncRoot)
        {
            if (!_evidences.Remove(evidenceId)) return;

            // Remove associated relations
            if (_outgoingRelations.TryGetValue(evidenceId, out var outgoingList))
            {
                foreach (var rel in outgoingList)
                {
                    _relations.Remove(rel.RelationId);
                    if (_incomingRelations.TryGetValue(rel.TargetEvidenceId, out var incomingList))
                    {
                        incomingList.Remove(rel);
                    }
                }
                _outgoingRelations.Remove(evidenceId);
            }

            if (_incomingRelations.TryGetValue(evidenceId, out var incomingRels))
            {
                foreach (var rel in incomingRels)
                {
                    _relations.Remove(rel.RelationId);
                    if (_outgoingRelations.TryGetValue(rel.SourceEvidenceId, out var sourceOutgoingList))
                    {
                        sourceOutgoingList.Remove(rel);
                    }
                }
                _incomingRelations.Remove(evidenceId);
            }
        }
    }

    public void Clear()
    {
        lock (_syncRoot)
        {
            _evidences.Clear();
            _relations.Clear();
            _outgoingRelations.Clear();
            _incomingRelations.Clear();
        }
    }
}
