using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Node representation in the Code Graph Dependency Network.
/// </summary>
public record CodeGraphNode(
    string NodeId,
    string NodeType,
    string FilePath,
    IReadOnlyList<string> Neighbors
);

/// <summary>
/// Result of Graph Convolutional Network (GCN) node aggregation over project dependencies.
/// </summary>
public record CodeGraphResult(
    IReadOnlyList<CodeGraphNode> Nodes,
    IReadOnlyDictionary<string, double> ImportanceScores,
    double GraphDensity
);

/// <summary>
/// Code Graph Convolutional Analyzer implementing GCN aggregation H^(l+1) = sigma(D^(-0.5) * A * D^(-0.5) * H^(l) * W^(l)).
/// Design rationale: Builds a project-wide code dependency graph and aggregates cross-file symbol relationships.
/// </summary>
public class CodeGraphAnalyzer
{
    private readonly ConcurrentDictionary<string, HashSet<string>> _adjacencyList = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _symbolDeclarations = new(StringComparer.OrdinalIgnoreCase);

    public int DeclarationsCount => _symbolDeclarations.Count;
    public int AdjacencyListCount => _adjacencyList.Count;

    private const int MaxSymbolDeclarations = 20000;
    private const int MaxGraphNodes = 2000;

    public void RegisterSymbolDeclaration(string symbolName, string filePath)
    {
        if (string.IsNullOrWhiteSpace(symbolName) || string.IsNullOrWhiteSpace(filePath)) return;

        // Eviction check: if capacity exceeded, prune older elements to control RAM footprint
        if (_symbolDeclarations.Count >= MaxSymbolDeclarations)
        {
            var keysToRemove = _symbolDeclarations.Keys.Take(100).ToList();
            foreach (var key in keysToRemove)
            {
                _symbolDeclarations.TryRemove(key, out _);
            }
        }

        _symbolDeclarations[symbolName] = filePath;
    }

    public string? ResolveSymbolFile(string symbolName)
    {
        if (string.IsNullOrWhiteSpace(symbolName)) return null;
        return _symbolDeclarations.TryGetValue(symbolName, out var file) ? file : null;
    }

    /// <summary>
    /// Removes all outbound dependencies for a node and cleans up its declarations before re-analyzing.
    /// </summary>
    public void InvalidateNode(string node)
    {
        if (string.IsNullOrWhiteSpace(node)) return;

        // Remove node as source of dependencies
        _adjacencyList.TryRemove(node, out _);

        // Remove from other nodes' neighbor sets (undirected cleanup)
        foreach (var key in _adjacencyList.Keys)
        {
            if (_adjacencyList.TryGetValue(key, out var set))
            {
                lock (set)
                {
                    set.Remove(node);
                }
            }
        }

        // Clean up symbol declarations belonging to this file
        var keysToRemove = _symbolDeclarations.Where(kvp => kvp.Value.Equals(node, StringComparison.OrdinalIgnoreCase))
                                             .Select(kvp => kvp.Key)
                                             .ToList();
        foreach (var key in keysToRemove)
        {
            _symbolDeclarations.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// Adds a directed or undirected dependency edge between two code nodes.
    /// </summary>
    public void AddDependency(string sourceNode, string targetNode)
    {
        if (string.IsNullOrWhiteSpace(sourceNode) || string.IsNullOrWhiteSpace(targetNode)) return;

        // Eviction check: if graph capacity exceeded, prune older nodes
        if (_adjacencyList.Count >= MaxGraphNodes)
        {
            var keysToRemove = _adjacencyList.Keys.Take(50).ToList();
            foreach (var key in keysToRemove)
            {
                _adjacencyList.TryRemove(key, out _);
            }
        }

        var set = _adjacencyList.GetOrAdd(sourceNode, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        lock (set)
        {
            set.Add(targetNode);
        }

        var targetSet = _adjacencyList.GetOrAdd(targetNode, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        lock (targetSet)
        {
            targetSet.Add(sourceNode);
        }
    }

    /// <summary>
    /// Computes Graph Convolutional Network (GCN) layer updates and returns node importance scores.
    /// Formula: H^(l+1) = sigma(D^(-0.5) * A * D^(-0.5) * H^(l))
    /// </summary>
    public CodeGraphResult AnalyzeGraph()
    {
        var nodeIds = _adjacencyList.Keys.ToList();
        if (nodeIds.Count == 0)
        {
            return new CodeGraphResult(Array.Empty<CodeGraphNode>(), new Dictionary<string, double>(), 0.0);
        }

        int n = nodeIds.Count;
        var nodeMap = nodeIds.Select((id, idx) => (id, idx)).ToDictionary(x => x.id, x => x.idx);

        // Initial node features H^(0) (degree-based initial state)
        double[] hCurrent = new double[n];
        for (int i = 0; i < n; i++)
        {
            hCurrent[i] = Math.Max(1.0, _adjacencyList[nodeIds[i]].Count);
        }

        // GCN Convolutional Layer Update
        double[] hNext = new double[n];
        for (int i = 0; i < n; i++)
        {
            string nodeId = nodeIds[i];
            var neighbors = _adjacencyList[nodeId];
            double degreeI = Math.Max(1.0, neighbors.Count);

            double agg = hCurrent[i] / degreeI; // Self-loop normalization
            foreach (var neighbor in neighbors)
            {
                if (nodeMap.TryGetValue(neighbor, out int j))
                {
                    double degreeJ = Math.Max(1.0, _adjacencyList[neighbor].Count);
                    double normWeight = 1.0 / Math.Sqrt(degreeI * degreeJ);
                    agg += normWeight * hCurrent[j];
                }
            }

            // Nonlinear Activation Function (ReLU)
            hNext[i] = Math.Max(0.0, agg);
        }

        double maxScore = Math.Max(1e-6, hNext.Max());
        var importanceScores = new Dictionary<string, double>();
        var nodes = new List<CodeGraphNode>();

        for (int i = 0; i < n; i++)
        {
            string id = nodeIds[i];
            double normScore = Math.Clamp(hNext[i] / maxScore, 0.1, 1.0);
            importanceScores[id] = normScore;

            nodes.Add(new CodeGraphNode(id, "SymbolNode", id, _adjacencyList[id].ToList()));
        }

        double edgeCount = _adjacencyList.Values.Sum(set => set.Count) / 2.0;
        double maxEdges = Math.Max(1.0, (n * (n - 1)) / 2.0);
        double graphDensity = Math.Clamp(edgeCount / maxEdges, 0.0, 1.0);

        return new CodeGraphResult(nodes, importanceScores, graphDensity);
    }
}
