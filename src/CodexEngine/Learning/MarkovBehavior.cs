using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Core;
using CodexEngine.Persistence;

namespace CodexEngine.Learning;

/// <summary>
/// Singleton service predicting developer file navigation using a First-Order Markov Chain.
/// Design rationale: First-Order Markov Chain predicts next file using conditional probability P(B|A) in an ultra-fast statistical model with 0% idle CPU footprint.
/// </summary>
public class MarkovBehavior
{
    private readonly WriteBatcher _writeBatcher;
    private readonly Database? _database;
    private readonly AdaptiveErrorBudget? _errorBudget;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, int>> _transitions = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _visitLock = new();
    private string? _lastVisitedFile;

    public MarkovBehavior(WriteBatcher writeBatcher, Database? database = null, AdaptiveErrorBudget? errorBudget = null)
    {
        _writeBatcher = writeBatcher ?? throw new ArgumentNullException(nameof(writeBatcher));
        _database = database;
        _errorBudget = errorBudget;
        LoadFromDatabase();
    }

    private void LoadFromDatabase()
    {
        if (_database == null) return;

        try
        {
            using var connection = _database.CreateConnection();
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT from_file, to_file, transition_count FROM markov_transitions;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                string fromFile = reader.GetString(0);
                string toFile = reader.GetString(1);
                int count = reader.GetInt32(2);

                var targets = _transitions.GetOrAdd(fromFile, _ => new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase));
                targets[toFile] = count;
            }
        }
        catch (Exception ex)
        {
            _errorBudget?.RecordFailure("MarkovBehavior", ex);
        }
    }

    /// <summary>
    /// Tracks an interactive file visit and automatically records a Markov transition from the previously visited file.
    /// Held on the singleton MarkovBehavior so transient tool wrappers maintain sequential navigation history.
    /// </summary>
    public void RecordVisit(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        string? previous;
        lock (_visitLock)
        {
            previous = _lastVisitedFile;
            _lastVisitedFile = filePath;
        }

        if (!string.IsNullOrWhiteSpace(previous) && !previous.Equals(filePath, StringComparison.OrdinalIgnoreCase))
        {
            RecordTransition(previous, filePath);
        }
    }

    /// <summary>
    /// Records a transition from source file to target file.
    /// </summary>
    public void RecordTransition(string fromFile, string toFile)
    {
        if (string.IsNullOrWhiteSpace(fromFile) || string.IsNullOrWhiteSpace(toFile) || fromFile.Equals(toFile, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var targets = _transitions.GetOrAdd(fromFile, _ => new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase));
        targets.AddOrUpdate(toFile, 1, (_, count) => count + 1);

        _writeBatcher.Enqueue(new RecordTransitionOp(fromFile, toFile));
    }

    /// <summary>
    /// Predicts the next file the developer is likely to visit based on currentFile and minimum confidence threshold.
    /// Returns null if highest P(ToFile | FromFile) < minConfidence.
    /// Design rationale: Requiring minConfidence prevents random predictions when transitions are dispersed.
    /// </summary>
    public string? PredictNext(string currentFile, double minConfidence = 0.4)
    {
        if (string.IsNullOrWhiteSpace(currentFile))
            return null;

        Dictionary<string, int>? aggregatedTargets = null;

        if (_transitions.TryGetValue(currentFile, out var exactTargets) && !exactTargets.IsEmpty)
        {
            aggregatedTargets = exactTargets.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            // Fallback: normalize by basename so MCP tools can query "OrderController.cs" cleanly
            string targetFileName = System.IO.Path.GetFileName(currentFile);
            foreach (var (fromKey, targets) in _transitions)
            {
                if (System.IO.Path.GetFileName(fromKey).Equals(targetFileName, StringComparison.OrdinalIgnoreCase))
                {
                    aggregatedTargets ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (var (toKey, count) in targets)
                    {
                        aggregatedTargets[toKey] = aggregatedTargets.TryGetValue(toKey, out int existing)
                            ? existing + count
                            : count;
                    }
                }
            }
        }

        if (aggregatedTargets == null || aggregatedTargets.Count == 0)
            return null;

        int totalTransitions = aggregatedTargets.Values.Sum();
        if (totalTransitions == 0)
            return null;

        string? bestTarget = null;
        double maxProb = 0.0;

        foreach (var (targetFile, count) in aggregatedTargets)
        {
            double prob = (double)count / totalTransitions;
            if (prob > maxProb)
            {
                maxProb = prob;
                bestTarget = targetFile;
            }
        }

        return maxProb >= minConfidence ? bestTarget : null;
    }
}
