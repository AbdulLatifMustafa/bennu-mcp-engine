using System;

namespace CodexEngine.Persistence;

/// <summary>
/// Abstract base record representing queued asynchronous SQLite write operations.
/// Design rationale: Immutable C# records ensure thread safety when enqueued across channels and processed in batch transactions.
/// </summary>
public abstract record WriteOp;

// ─── Existing Operations ──────────────────────────────────────────────────────

/// <summary>Represents an operation to update or insert a Beta-Binomial tendency record.</summary>
public sealed record UpsertTendencyOp(
    string Scope,
    string Dimension,
    double Alpha,
    double Beta,
    DateTime LastSeen
) : WriteOp;

/// <summary>Represents an operation to record a Markov file transition.</summary>
public sealed record RecordTransitionOp(
    string FromFile,
    string ToFile
) : WriteOp;

/// <summary>Represents an operation to record a Git developer session.</summary>
public sealed record RecordGitSessionOp(
    string Developer,
    DateTime StartedAt,
    DateTime CommittedAt
) : WriteOp;

// ─── New Full-Persistence Operations ─────────────────────────────────────────

/// <summary>Persists a long-term episodic memory episode (commit session).</summary>
public sealed record RecordEpisodicEpisodeOp(
    string EpisodeId,
    string Scope,
    string Rationale,
    string ChangedFilesJson,   // JSON array e.g. ["file1.cs","file2.cs"]
    bool BuildSuccess,
    DateTime RecordedAt
) : WriteOp;

/// <summary>Persists a causal inference observation triplet (cause, effect, confounder).</summary>
public sealed record UpsertCausalObservationOp(
    string Cause,
    string Effect,
    string Confounder,
    int Count,
    int CoOccurred,
    DateTime LastSeen
) : WriteOp;

/// <summary>Persists a temporal workflow sequence for GSP pattern mining.</summary>
public sealed record RecordTemporalSequenceOp(
    string SequenceId,
    string FileSequenceJson,   // JSON array e.g. ["Program.cs","Database.cs"]
    DateTime RecordedAt
) : WriteOp;

/// <summary>Persists a Bayesian belief posterior for a developer style.</summary>
public sealed record UpsertBayesianBeliefOp(
    string Proposition,
    double Posterior,
    int ObservationCount,
    DateTime LastUpdated
) : WriteOp;

/// <summary>Persists a struggle signal detected by the Debugging Sentinel.</summary>
public sealed record RecordStruggleSignalOp(
    string SignalId,
    string Scope,
    string FilePath,
    string SignalType,
    double Intensity,
    DateTime RecordedAt
) : WriteOp;

/// <summary>Persists a unified intelligence analysis result per file per project.</summary>
public sealed record UpsertFileAnalysisCacheOp(
    string ProjectPath,
    string FilePath,
    string ContentHash,
    double RiskScore,
    string SecurityFindingsJson,
    string StylePatternsJson,
    string? SemanticEnrichmentJson,
    int AnalysisVersion,
    string CommitteeVerdict,
    double CommitteeScore,
    string Intent,
    DateTime AnalyzedAt,
    string? FullReportJson = null
) : WriteOp;

// ─── Cognitive State Operations ──────────────────────────────────────────────

public sealed record RecordGoalOp(
    string GoalId,
    string Title,
    string Status,
    DateTime CreatedAt
) : WriteOp;

public sealed record RecordDecisionOp(
    string DecisionId,
    string GoalId,
    string HypothesisId,
    double Utility,
    string Rationale,
    DateTime RecordedAt
) : WriteOp;

public sealed record RecordProvenanceEdgeOp(
    string EdgeId,
    string SourceId,
    string TargetId,
    string Relation,
    DateTime RecordedAt
) : WriteOp;

public sealed record RecordActionOutcomeOp(
    string ActionId,
    bool IsSuccess,
    string LogOutput,
    double DurationMs,
    DateTime RecordedAt
) : WriteOp;
