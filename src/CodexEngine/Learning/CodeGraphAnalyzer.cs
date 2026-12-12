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

        // Eviction check: if graph capacity exceeded, prune older nodes and reverse incident edges
        if (_adjacencyList.Count >= MaxGraphNodes)
        {
            var keysToRemove = _adjacencyList.Keys.Take(50).ToList();
            foreach (var key in keysToRemove)
            {
                if (_adjacencyList.TryRemove(key, out var removedNeighbors))
                {
                    string[] neighborsSnapshot;
                    lock (removedNeighbors)
                    {
                        neighborsSnapshot = removedNeighbors.ToArray();
                    }

                    foreach (var neighbor in neighborsSnapshot)
                    {
                        if (_adjacencyList.TryGetValue(neighbor, out var revSet))
                        {
                            lock (revSet)
                            {
                                revSet.Remove(key);
                            }
                        }
                    }
                }
            }
        }

        if (string.Equals(sourceNode, targetNode, StringComparison.OrdinalIgnoreCase))
        {
            _adjacencyList.GetOrAdd(sourceNode, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            return;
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
    /// Computes 2-layer symmetric normalized Graph Convolutional Network (GCN) propagation
    /// H^(l+1) = ReLU(D_tilde^(-0.5) * (A + I) * D_tilde^(-0.5) * H^(l)) over a thread-safe graph snapshot.
    /// </summary>
    public CodeGraphResult AnalyzeGraph()
    {
        var snapshot = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in _adjacencyList)
        {
            lock (kvp.Value)
            {
                snapshot[kvp.Key] = kvp.Value
                    .Where(n => !string.Equals(n, kvp.Key, StringComparison.OrdinalIgnoreCase))
                    .ToArray();
            }
        }

        if (snapshot.Count == 0)
        {
            return new CodeGraphResult(Array.Empty<CodeGraphNode>(), new Dictionary<string, double>(), 0.0);
        }

        var nodeIds = snapshot.Keys.ToList();
        int n = nodeIds.Count;
        var nodeMap = new Dictionary<string, int>(n, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < n; i++) nodeMap[nodeIds[i]] = i;

        // Build adjacency index lists & self-loop augmented degrees (d_tilde_i = deg(i) + 1)
        var neighborIndices = new int[n][];
        double[] dTilde = new double[n];
        double totalDirectedEdges = 0.0;

        for (int i = 0; i < n; i++)
        {
            var validIndices = new List<int>();
            foreach (string neighbor in snapshot[nodeIds[i]])
            {
                if (nodeMap.TryGetValue(neighbor, out int j) && j != i)
                {
                    validIndices.Add(j);
                }
            }
            neighborIndices[i] = validIndices.ToArray();
            dTilde[i] = validIndices.Count + 1.0;
            totalDirectedEdges += validIndices.Count;
        }

        // Initial node features H^(0) from augmented degree centrality
        double[] hCurrent = new double[n];
        for (int i = 0; i < n; i++)
        {
            hCurrent[i] = Math.Max(1.0, neighborIndices[i].Length);
        }

        // 2-layer symmetric normalized GCN message passing with ReLU activation
        double[] hNext = new double[n];
        for (int layer = 0; layer < 2; layer++)
        {
            for (int i = 0; i < n; i++)
            {
                double agg = hCurrent[i] / dTilde[i]; // Self-loop term (1 / sqrt(d_i * d_i))
                foreach (int j in neighborIndices[i])
                {
                    double normWeight = 1.0 / Math.Sqrt(dTilde[i] * dTilde[j]);
                    agg += normWeight * hCurrent[j];
                }
                hNext[i] = Math.Max(0.0, agg);
            }
            Array.Copy(hNext, hCurrent, n);
        }

        double maxScore = Math.Max(1e-6, hCurrent.Max());
        var importanceScores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var nodes = new List<CodeGraphNode>(n);

        for (int i = 0; i < n; i++)
        {
            string id = nodeIds[i];
            double normScore = Math.Clamp(hCurrent[i] / maxScore, 0.1, 1.0);
            importanceScores[id] = normScore;
            nodes.Add(new CodeGraphNode(id, "SymbolNode", id, snapshot[id]));
        }

        double edgeCount = totalDirectedEdges / 2.0;
        double maxEdges = Math.Max(1.0, (n * (n - 1)) / 2.0);
        double graphDensity = Math.Clamp(edgeCount / maxEdges, 0.0, 1.0);

        return new CodeGraphResult(nodes, importanceScores, graphDensity);
    }
}
