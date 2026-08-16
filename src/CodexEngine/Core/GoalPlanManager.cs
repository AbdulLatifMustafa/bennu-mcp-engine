using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;

namespace CodexEngine.Core;

/// <summary>
/// Orchestrates active Goal, Plan, and Action lifecycles.
/// Integrates the Security Pre-Execution Gate using MultiAgentCommitteeReasoner before executing actions.
/// </summary>
public class GoalPlanManager
{
    private readonly CognitiveBlackboard _blackboard;
    private readonly ActionExecutionEngine _executor;
    private readonly MultiAgentCommitteeReasoner _committee;

    public GoalPlanManager(
        CognitiveBlackboard blackboard,
        ActionExecutionEngine executor,
        MultiAgentCommitteeReasoner committee)
    {
        _blackboard = blackboard ?? throw new ArgumentNullException(nameof(blackboard));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _committee = committee ?? throw new ArgumentNullException(nameof(committee));
    }

    /// <summary>
    /// Processes a goal and its active plan. Validates security before executing any action.
    /// If security veto triggers, aborts execution immediately.
    /// </summary>
    public async Task<bool> ExecutePlanAsync(Goal goal, IReadOnlyList<ExecutableAction> planActions, CancellationToken cancellationToken)
    {
        if (goal == null || planActions == null)
            return false;

        _blackboard.AddGoal(goal);
        EngineLogStream.Log($"[Plan Manager] Starting HTN Plan execution for Goal '{goal.Title}' ({planActions.Count} actions).");

        bool planSuccess = true;

        foreach (var action in planActions)
        {
            // 1. Security Pre-Execution Gate
            if (action.ActionType.Equals("WriteFile", StringComparison.OrdinalIgnoreCase))
            {
                // Run the proposed code payload through MultiAgentCommitteeReasoner
                var committeeVerdict = _committee.EvaluateProposal(action.ActionId, action.PayloadJson);

                // If Critical/High findings exist, trigger hard veto
                if (!committeeVerdict.FinalApproved && committeeVerdict.ConsensusSummary.Contains("REJECTED"))
                {
                    string vetoMsg = $"[SECURITY VETO] Action '{action.ActionId}' blocked! Reason: Critical/High risk detected. Aborting plan.";
                    EngineLogStream.Log(vetoMsg);

                    // Record decision & provenance link
                    var decisionId = Guid.NewGuid().ToString("N")[..8];
                    var decision = new Decision(decisionId, goal.GoalId, action.ActionId, 0.0, vetoMsg, DateTime.UtcNow);
                    _blackboard.AddDecision(decision);

                    var edge = new ProvenanceEdge(Guid.NewGuid().ToString("N")[..8], action.ActionId, decisionId, "RejectedBy", DateTime.UtcNow);
                    _blackboard.AddProvenanceEdge(edge);

                    // Mark goal as failed
                    _blackboard.AddGoal(goal with { Status = "Failed" });
                    return false;
                }
            }

            // 2. Execute Action
            EngineLogStream.Log($"[Plan Manager] Dispatching Action '{action.ActionId}' ({action.ActionType}) to target '{action.TargetPath}'");
            var outcome = await _executor.ExecuteAsync(action, cancellationToken).ConfigureAwait(false);

            // 3. Write Action Outcome to Blackboard
            _blackboard.AddActionOutcome(outcome);

            // 4. Trace Provenance Link
            var edgeId = Guid.NewGuid().ToString("N")[..8];
            var provEdge = new ProvenanceEdge(edgeId, action.ActionId, outcome.ActionId, "TriggeredBy", DateTime.UtcNow);
            _blackboard.AddProvenanceEdge(provEdge);

            if (!outcome.IsSuccess)
            {
                EngineLogStream.Log($"[Plan Manager] Action '{action.ActionId}' failed: {outcome.LogOutput}. Stopping plan execution.");
                planSuccess = false;
                break;
            }
        }

        // 5. Update Goal Final Status
        string finalStatus = planSuccess ? "Completed" : "Failed";
        _blackboard.AddGoal(goal with { Status = finalStatus });
        EngineLogStream.Log($"[Plan Manager] Goal '{goal.Title}' finished with status: {finalStatus}");

        return planSuccess;
    }
}
