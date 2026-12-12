using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public class ClaimVerdict
{
    public string Claim { get; set; } = "";
    public string Status { get; set; } = "UNPROVEN"; // CONFIRMED, PROBABLE, PARTIAL, UNPROVEN, CONTRADICTED
    public double Confidence { get; set; }
    public List<string> EvidenceIds { get; set; } = new();
}

public class CapabilityVerdict
{
    public string Parser { get; set; } = "UNSUPPORTED"; // PROVEN, PARTIAL, UNPROVEN, UNSUPPORTED
    public string SymbolResolution { get; set; } = "UNSUPPORTED";
    public string SameFileCallGraph { get; set; } = "UNSUPPORTED";
    public string CrossFileCallGraph { get; set; } = "UNSUPPORTED";
    public string IntraProceduralDFG { get; set; } = "UNSUPPORTED";
    public string InterProceduralDFG { get; set; } = "UNSUPPORTED";
    public string IntraProceduralTaint { get; set; } = "UNSUPPORTED";
    public string InterProceduralTaint { get; set; } = "UNSUPPORTED";
}

public class EngineeringVerdict
{
    public string VerdictId { get; set; } = "";
    public string LanguageId { get; set; } = "";
    public List<ClaimVerdict> Claims { get; set; } = new();
    public CapabilityVerdict Capabilities { get; set; } = new();

    public string StaticEvidenceStatus { get; set; } = "UNPROVEN";
    public string RuntimeEvidenceStatus { get; set; } = "UNPROVEN";
    public string McpEvidenceStatus { get; set; } = "UNPROVEN";
    public string CrossLayerCorrelationStatus { get; set; } = "UNPROVEN";
    public string FinalStatus { get; set; } = "UNPROVEN";
    public ProvenanceChain? ProvenanceChain { get; set; }
}

public class EngineeringKnowledgeGraph
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, List<string>> _fileToEvidence = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _fileToVerdict = new(StringComparer.Ordinal);
    
    public EvidenceGraph EvidenceGraph { get; } = new();
    private readonly Dictionary<string, EngineeringVerdict> _verdicts = new(StringComparer.Ordinal);
    
    public void RegisterEvidence(string filePath, EngineeringEvidence evidence)
    {
        if (evidence == null) return;
        lock (_syncRoot)
        {
            EvidenceGraph.AddEvidence(evidence);
            if (!_fileToEvidence.TryGetValue(filePath, out var list))
            {
                list = new List<string>();
                _fileToEvidence[filePath] = list;
            }
            list.Add(evidence.EvidenceId);
        }
    }

    public void RegisterRelation(EvidenceRelation relation)
    {
        if (relation == null) return;
        EvidenceGraph.AddRelation(relation);
    }

    public void RegisterVerdict(string filePath, string verdictId, EngineeringVerdict verdict)
    {
        if (verdict == null) return;
        lock (_syncRoot)
        {
            _verdicts[verdictId] = verdict;
            if (!_fileToVerdict.TryGetValue(filePath, out var list))
            {
                list = new List<string>();
                _fileToVerdict[filePath] = list;
            }
            list.Add(verdictId);
        }
    }

    public EngineeringVerdict? GetVerdict(string verdictId)
    {
        lock (_syncRoot)
        {
            return _verdicts.TryGetValue(verdictId, out var v) ? v : null;
        }
    }

    public IReadOnlyCollection<EngineeringVerdict> GetAllVerdicts()
    {
        lock (_syncRoot)
        {
            return _verdicts.Values.ToList();
        }
    }

    public IReadOnlyCollection<EngineeringVerdict> GetVerdictsForFile(string filePath)
    {
        lock (_syncRoot)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !_fileToVerdict.TryGetValue(filePath, out var verdictIds))
                return Array.Empty<EngineeringVerdict>();

            var result = new List<EngineeringVerdict>(verdictIds.Count);
            foreach (var id in verdictIds)
            {
                if (_verdicts.TryGetValue(id, out var v))
                    result.Add(v);
            }
            return result;
        }
    }

    public void InvalidateFile(string filePath)
    {
        lock (_syncRoot)
        {
            // Incremental invalidation: Remove all evidence associated with this file
            if (_fileToEvidence.TryGetValue(filePath, out var evidenceIds))
            {
                foreach (var id in evidenceIds)
                {
                    EvidenceGraph.RemoveEvidence(id);
                }
                _fileToEvidence.Remove(filePath);
            }

            // Remove all verdicts associated with this file
            if (_fileToVerdict.TryGetValue(filePath, out var verdictIds))
            {
                foreach (var id in verdictIds)
                {
                    _verdicts.Remove(id);
                }
                _fileToVerdict.Remove(filePath);
            }
        }
    }

    public void Clear()
    {
        lock (_syncRoot)
        {
            EvidenceGraph.Clear();
            _verdicts.Clear();
            _fileToEvidence.Clear();
            _fileToVerdict.Clear();
        }
    }
}
