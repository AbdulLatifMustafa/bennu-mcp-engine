using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public class CausalReasoningEngine
{
    private readonly ConstraintEngine _constraints;

    public CausalReasoningEngine(ConstraintEngine constraints)
    {
        _constraints = constraints;
    }

    public string AnalyzePath(
        EvidenceGraph graph, 
        string sourceId, 
        string sinkId,
        out List<string> pathEvidenceIds)
    {
        pathEvidenceIds = new List<string>();
        
        var source = graph.GetEvidence(sourceId);
        var sink = graph.GetEvidence(sinkId);
        if (source == null || sink == null)
            return "NO_TAINT_FLOW";

        // BFS path finding
        var queue = new Queue<List<string>>();
        queue.Enqueue(new List<string> { sourceId });
        var visited = new HashSet<string> { sourceId };

        List<string>? foundPath = null;

        while (queue.Count > 0)
        {
            var currentPath = queue.Dequeue();
            var lastNodeId = currentPath[^1];

            if (lastNodeId == sinkId)
            {
                foundPath = currentPath;
                break;
            }

            foreach (var rel in graph.GetOutgoing(lastNodeId))
            {
                if (rel.Type == RelationType.FlowsTo || rel.Type == RelationType.Calls)
                {
                    if (visited.Add(rel.TargetEvidenceId))
                    {
                        var newPath = new List<string>(currentPath) { rel.TargetEvidenceId };
                        queue.Enqueue(newPath);
                    }
                }
            }
        }

        if (foundPath == null)
            return "NO_TAINT_FLOW";

        pathEvidenceIds.AddRange(foundPath);

        // Check if any node in the path is a sanitizer
        foreach (var nodeId in foundPath)
        {
            var ev = graph.GetEvidence(nodeId);
            if (ev is CallEvidence call && _constraints.IsSanitized(call.CalleeName))
            {
                return "TAINT_FLOW_MITIGATED";
            }
        }

        return "CONFIRMED_TAINT_FLOW";
    }
}
