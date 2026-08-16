using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public class CodeMcpConnectionVerifier
{
    public bool VerifyChain(
        EvidenceGraph codeGraph,
        EvidenceGraph executionGraph,
        string startMethodSymbolId,
        string targetToolName,
        out List<string> provenChainNodes)
    {
        provenChainNodes = new List<string>();

        // 1. Check if method symbol exists in Code Graph
        var methodNode = codeGraph.GetEvidence(startMethodSymbolId);
        if (methodNode == null) return false;
        provenChainNodes.Add(startMethodSymbolId);

        // 2. Check for Call evidence linking Method to MCP Client call
        var calls = codeGraph.GetOutgoing(startMethodSymbolId)
            .Where(r => r.Type == RelationType.Calls)
            .Select(r => codeGraph.GetEvidence(r.TargetEvidenceId))
            .OfType<CallEvidence>()
            .ToList();

        var mcpCall = calls.FirstOrDefault(c => c.CalleeName.Contains("Call") || c.CalleeName.Contains(targetToolName));
        if (mcpCall == null) return false;
        provenChainNodes.Add(mcpCall.EvidenceId);

        // 3. Link call to McpExecutionEvidence in Execution Graph
        var execs = executionGraph.GetAllEvidences().OfType<McpExecutionEvidence>()
            .Where(e => e.ToolName.Equals(targetToolName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (execs.Count == 0) return false;
        var exec = execs[0];
        provenChainNodes.Add(exec.EvidenceId);

        // 4. Link McpExecutionEvidence to McpResultEvidence in Execution Graph
        var results = executionGraph.GetOutgoing(exec.EvidenceId)
            .Where(r => r.Type == RelationType.FlowsTo)
            .Select(r => executionGraph.GetEvidence(r.TargetEvidenceId))
            .OfType<McpResultEvidence>()
            .ToList();

        if (results.Count == 0) return false;
        provenChainNodes.Add(results[0].EvidenceId);

        return true;
    }
}
