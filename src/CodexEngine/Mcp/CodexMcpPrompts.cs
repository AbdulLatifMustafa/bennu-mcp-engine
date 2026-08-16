using System.ComponentModel;
using System.Text.Json;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Session;
using ModelContextProtocol.Server;

namespace CodexEngine.Mcp;

/// <summary>
/// Exposes MCP Prompts for initializing AI session context.
/// Design rationale: MCP prompts automatically inject active session snapshot context (SessionSnapshot) when an AI session starts.
/// </summary>
[McpServerPromptType]
public class CodexMcpPrompts
{
    private readonly SnapshotManager _snapshotManager;
    private readonly EpisodicWorkingMemory? _episodicMemory;
    private readonly TemporalPatternMiner? _temporalMiner;

    public CodexMcpPrompts(
        SnapshotManager snapshotManager,
        EpisodicWorkingMemory? episodicMemory = null,
        TemporalPatternMiner? temporalMiner = null)
    {
        _snapshotManager = snapshotManager ?? throw new ArgumentNullException(nameof(snapshotManager));
        _episodicMemory = episodicMemory;
        _temporalMiner = temporalMiner;
    }

    [McpServerPrompt(Name = "session_start")]
    [Description("Injects the active developer session snapshot context at session startup.")]
    public string GetSessionStartPrompt()
    {
        EngineLogStream.Log("[AI Communication] Connected AI model initialized session -> Received developer baseline & working memory prompt briefing");
        var snapshot = _snapshotManager.CreateSnapshot();
        string json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });

        var memorySnapshot = _episodicMemory?.GetWorkingMemorySnapshot() ?? Array.Empty<WorkingContextItem>();
        var temporalResult = _temporalMiner?.MinePatterns(minSupport: 1);

        return $"""
            You are operating with local Codex Engine statistical memory & deep intelligence context:

            [Session Snapshot]
            {json}

            [Active Working Memory (Last {memorySnapshot.Count} Files)]
            {JsonSerializer.Serialize(memorySnapshot, new JsonSerializerOptions { WriteIndented = true })}

            [Top Workflow Sequence Recommendation]
            {temporalResult?.TopRecommendation ?? "No temporal sequence patterns yet."}

            Instructions:
            - Respect high-confidence developer tendencies.
            - Pay special attention to any active struggle signals reported by DebuggingSentinel.
            - Predict likely file paths or dependencies where applicable.
            """;
    }

    [McpServerPrompt(Name = "code_review")]
    [Description("Provides structured code review instructions aligned with project tendencies and quality rules.")]
    public string GetCodeReviewPrompt()
    {
        EngineLogStream.Log("[AI Communication] Connected AI model requested code_review prompt");
        return $"""
            You are conducting a thorough, multi-layered code review for this project.

            Review Criteria:
            - Analyze structural complexity, AST correctness, and multi-language edge cases.
            - Check against developer tendency patterns and past struggle areas.
            - Provide actionable, AST-aware fix suggestions where applicable.
            """;
    }

    [McpServerPrompt(Name = "compact_start")]
    [Description("Provides an ultra-lightweight (<35 tokens) context prompt for simple 1-line or low-token tasks.")]
    public string GetCompactStartPrompt()
    {
        EngineLogStream.Log("[AI Communication] Compact session prompt requested (Adaptive Token Saver)");
        return "Context: Codex Engine AST active. Respect developer tendencies and maintain AST syntax integrity.";
    }
}
