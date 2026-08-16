using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public class EngineeringHypothesisEngine
{
    public string EvaluateCallHypothesis(
        EvidenceGraph graph, 
        string callerSymbolId, 
        string calleeName,
        out double confidence,
        out List<string> supportingEvidenceIds)
    {
        supportingEvidenceIds = new List<string>();
        confidence = 0.0;

        // Search for call evidence
        var calls = graph.GetAllEvidences().OfType<CallEvidence>()
            .Where(c => c.CallerSymbolId == callerSymbolId && c.CalleeName == calleeName)
            .ToList();

        if (calls.Count == 0)
        {
            return "UNPROVEN";
        }

        var call = calls[0];
        supportingEvidenceIds.Add(call.EvidenceId);

        // Check if there is a BindsTo relation from this call to a declaration
        var outgoing = graph.GetOutgoing(call.EvidenceId)
            .Where(r => r.Type == RelationType.BindsTo)
            .ToList();

        if (outgoing.Count == 0)
        {
            confidence = 0.3; // Low pattern-only confidence
            return "UNPROVEN";
        }

        var rel = outgoing[0];
        supportingEvidenceIds.Add(rel.TargetEvidenceId);

        var targetDecl = graph.GetEvidence(rel.TargetEvidenceId) as DeclarationEvidence;
        if (targetDecl != null)
        {
            double crossFileFactor = targetDecl.SourceFile == call.SourceFile ? 1.0 : 0.0;
            double consistencyFactor = rel.Status == RelationStatus.CONTRADICTED ? 0.0 : 1.0;

            confidence = ConfidenceEngine.Instance.CalculateConfidence(
                authority: ConfidenceEngine.Instance.DetermineAuthority(call.Provenance),
                completeness: 1.0,
                scope: 1.0,
                crossFile: crossFileFactor,
                depth: 1.0,
                consistency: consistencyFactor
            );

            if (rel.Status == RelationStatus.CONTRADICTED || consistencyFactor == 0.0)
            {
                return "CONTRADICTED";
            }

            if (confidence >= 0.8)
                return "CONFIRMED";
            if (confidence > 0.0)
                return "PROBABLE";
        }

        return "PARTIAL";
    }
}
