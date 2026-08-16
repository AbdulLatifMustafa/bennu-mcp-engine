using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Persistence;

namespace CodexEngine.Core.CognitiveState;

/// <summary>
/// Thread-safe in-memory Blackboard and Cognitive State coordinator.
/// Holds temporary and structured knowledge nodes and delegates database persistence to WriteBatcher.
/// </summary>
public class CognitiveBlackboard
{
    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;

    private readonly ConcurrentDictionary<string, Evidence> _evidence = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Observation> _observations = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Fact> _facts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Belief> _beliefs = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Goal> _goals = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Decision> _decisions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ActionOutcome> _actionOutcomes = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentBag<ProvenanceEdge> _provenanceEdges = new();

    public CognitiveBlackboard(WriteBatcher? writeBatcher = null, Database? database = null)
    {
        _writeBatcher = writeBatcher;
        _database = database;
        LoadFromDatabase();
    }

    private void LoadFromDatabase()
    {
        if (_database == null) return;

        try
        {
            using var conn = _database.CreateConnection();
            conn.Open();

            // 1. Load Goals
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT goal_id, title, status, created_at FROM goals;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string id = reader.GetString(0);
                    string title = reader.GetString(1);
                    string status = reader.GetString(2);
                    DateTime dt = DateTime.TryParse(reader.GetString(3), out var temp) ? temp : DateTime.UtcNow;
                    _goals[id] = new Goal(id, title, status, dt);
                }
            }

            // 2. Load Decisions
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT decision_id, goal_id, hypothesis_id, utility, rationale, recorded_at FROM decisions;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string id = reader.GetString(0);
                    string goalId = reader.GetString(1);
                    string hypId = reader.GetString(2);
                    double utility = reader.GetDouble(3);
                    string rationale = reader.GetString(4);
                    DateTime dt = DateTime.TryParse(reader.GetString(5), out var temp) ? temp : DateTime.UtcNow;
                    _decisions[id] = new Decision(id, goalId, hypId, utility, rationale, dt);
                }
            }

            // 3. Load Provenance Edges
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT edge_id, source_id, target_id, relation, recorded_at FROM provenance_edges;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string id = reader.GetString(0);
                    string src = reader.GetString(1);
                    string target = reader.GetString(2);
                    string rel = reader.GetString(3);
                    DateTime dt = DateTime.TryParse(reader.GetString(4), out var temp) ? temp : DateTime.UtcNow;
                    _provenanceEdges.Add(new ProvenanceEdge(id, src, target, rel, dt));
                }
            }

            // 4. Load Action Outcomes
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT action_id, is_success, output, duration_ms, recorded_at FROM action_outcomes;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string id = reader.GetString(0);
                    bool success = reader.GetInt32(1) == 1;
                    string output = reader.GetString(2);
                    double duration = reader.GetDouble(3);
                    DateTime dt = DateTime.TryParse(reader.GetString(4), out var temp) ? temp : DateTime.UtcNow;
                    _actionOutcomes[id] = new ActionOutcome(id, success, output, duration, dt);
                }
            }
        }
        catch { /* tolerate missing schema/database files on bootstrap */ }
    }

    // ── Writes ───────────────────────────────────────────────────────────────

    public void AddEvidence(Evidence e)
    {
        _evidence[e.EvidenceId] = e;
    }

    public void AddObservation(Observation obs)
    {
        _observations[obs.ObservationId] = obs;
    }

    public void AddFact(Fact f)
    {
        _facts[f.FactId] = f;
    }

    public void AddBelief(Belief b)
    {
        _beliefs[b.BeliefId] = b;
    }

    public void AddGoal(Goal g)
    {
        _goals[g.GoalId] = g;
        _writeBatcher?.Enqueue(new RecordGoalOp(g.GoalId, g.Title, g.Status, g.CreatedAt));
    }

    public void AddDecision(Decision d)
    {
        _decisions[d.DecisionId] = d;
        _writeBatcher?.Enqueue(new RecordDecisionOp(d.DecisionId, d.GoalId, d.ChosenHypothesisId, d.ExpectedUtility, d.Rationale, d.DecidedAt));
    }

    public void AddProvenanceEdge(ProvenanceEdge edge)
    {
        _provenanceEdges.Add(edge);
        _writeBatcher?.Enqueue(new RecordProvenanceEdgeOp(edge.EdgeId, edge.SourceId, edge.TargetId, edge.Relation, edge.RecordedAt));
    }

    public void AddActionOutcome(ActionOutcome outcome)
    {
        _actionOutcomes[outcome.ActionId] = outcome;
        _writeBatcher?.Enqueue(new RecordActionOutcomeOp(outcome.ActionId, outcome.IsSuccess, outcome.LogOutput, outcome.DurationMs, outcome.CompletedAt));
    }

    // ── Queries ──────────────────────────────────────────────────────────────

    public IReadOnlyList<Goal> GetActiveGoals()
    {
        return _goals.Values.Where(g => g.Status == "Active" || g.Status == "Pending").ToList();
    }

    public Goal? GetGoal(string goalId)
    {
        return _goals.TryGetValue(goalId, out var g) ? g : null;
    }

    public IReadOnlyList<ProvenanceEdge> GetProvenanceTrace(string targetId)
    {
        return _provenanceEdges.Where(e => e.TargetId.Equals(targetId, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public IReadOnlyList<Belief> GetAllBeliefs()
    {
        return _beliefs.Values.ToList();
    }
}
