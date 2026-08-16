namespace CodexEngine.Session;

/// <summary>
/// Immutable record capturing a point-in-time snapshot of the active developer session.
/// Design rationale: Immutable C# record guarantees thread-safe read snapshots when passed to MCP prompts.
/// </summary>
public record SessionSnapshot(
    string ProjectPath,
    string DeveloperScope,
    string? ActiveFile,
    IReadOnlyList<string> RecentFiles,
    IReadOnlyDictionary<string, double> FilteredTendencies,
    IReadOnlyList<string> ActiveStruggles,
    DateTime CreatedAt
);
