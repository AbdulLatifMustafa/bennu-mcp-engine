using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Status of a task in the Hierarchical Task Network (HTN).
/// </summary>
public enum TaskStatus
{
    Pending,
    InProgress,
    Completed,
    Failed
}

/// <summary>
/// Node in the Hierarchical Task Network.
/// </summary>
public record TaskPlanNode(
    string TaskId,
    string Title,
    string Category,
    TaskStatus Status,
    IReadOnlyList<TaskPlanNode> SubTasks
);

/// <summary>
/// Result of HTN Hierarchical Task Planning.
/// </summary>
public record HierarchicalPlanResult(
    string GoalTitle,
    TaskPlanNode RootNode,
    int TotalTasks,
    int CompletedTasks,
    double ProgressPercentage
);

/// <summary>
/// Rule-Based Hierarchical Task Network (HTN) Planner decomposing high-level coding goals into structured sub-goals and atomic tasks.
/// Design rationale: Enables structured step-by-step reasoning for multi-file feature development and architectural changes using domain heuristics.
/// </summary>
public class HierarchicalTaskPlanner
{
    /// <summary>
    /// Decomposes a high-level coding goal into a hierarchical task network.
    /// </summary>
    public HierarchicalPlanResult CreatePlan(string goalTitle, IReadOnlyList<string> targetFiles, string? preferredStyle = null)
    {
        if (string.IsNullOrWhiteSpace(goalTitle))
        {
            goalTitle = "Generic Refactoring Goal";
        }

        var subGoalNodes = new List<TaskPlanNode>();

        // 1. Sub-Goal: Design & Architecture Data Models
        var modelTasks = targetFiles
            .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.Contains("Model", StringComparison.OrdinalIgnoreCase))
            .Select((f, idx) => new TaskPlanNode($"task_model_{idx + 1}", $"Verify data contract for {f}", "DataModel", TaskStatus.Pending, Array.Empty<TaskPlanNode>()))
            .ToList();

        var modelSubGoal = new TaskPlanNode("subgoal_models", "Design & Verify Data Contracts", "Architecture", TaskStatus.Pending, modelTasks);
        subGoalNodes.Add(modelSubGoal);

        // 2. Sub-Goal: Business Logic Implementation
        var logicTasks = targetFiles
            .Select((f, idx) => new TaskPlanNode($"task_logic_{idx + 1}", $"Implement business rules in {f}", "Logic", TaskStatus.Pending, Array.Empty<TaskPlanNode>()))
            .ToList();

        var logicSubGoal = new TaskPlanNode("subgoal_logic", "Implement Core Logic", "BusinessLogic", TaskStatus.Pending, logicTasks);
        subGoalNodes.Add(logicSubGoal);

        // 2.5 Style Alignment Sub-Goal (Dynamic selection based on Thompson Sampling)
        if (!string.IsNullOrEmpty(preferredStyle) && !preferredStyle.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            var styleTasks = new List<TaskPlanNode>
            {
                new("task_style_1", $"Align code syntax and formatting to preferred style: {preferredStyle}", "StyleAlignment", TaskStatus.Pending, Array.Empty<TaskPlanNode>())
            };
            var styleSubGoal = new TaskPlanNode("subgoal_style", "Apply Developer Style Adaptation", "Style", TaskStatus.Pending, styleTasks);
            subGoalNodes.Add(styleSubGoal);
        }

        // 3. Sub-Goal: Security & Quality Verification
        var secTasks = new List<TaskPlanNode>
        {
            new("task_sec_1", "Run Polyglot Taint Analysis Check", "Security", TaskStatus.Pending, Array.Empty<TaskPlanNode>()),
            new("task_sec_2", "Run Dry-Run Build & Test Suite Verification", "Verification", TaskStatus.Pending, Array.Empty<TaskPlanNode>())
        };

        var secSubGoal = new TaskPlanNode("subgoal_security", "Security & Verification Suite", "Quality", TaskStatus.Pending, secTasks);
        subGoalNodes.Add(secSubGoal);

        var root = new TaskPlanNode("root_plan", goalTitle, "RootGoal", TaskStatus.InProgress, subGoalNodes);

        int totalTasks = CountTasks(root);
        int completedTasks = CountCompletedTasks(root);
        double progressPct = totalTasks > 0 ? (double)completedTasks / totalTasks : 0.0;

        return new HierarchicalPlanResult(goalTitle, root, totalTasks, completedTasks, progressPct);
    }

    private static int CountTasks(TaskPlanNode node)
    {
        int count = node.SubTasks.Count == 0 ? 1 : 0;
        foreach (var child in node.SubTasks)
        {
            count += CountTasks(child);
        }
        return count;
    }

    private static int CountCompletedTasks(TaskPlanNode node)
    {
        int count = (node.SubTasks.Count == 0 && node.Status == TaskStatus.Completed) ? 1 : 0;
        foreach (var child in node.SubTasks)
        {
            count += CountCompletedTasks(child);
        }
        return count;
    }
}
