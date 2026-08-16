using System;
using System.Collections.Generic;

namespace CodexEngine.Core.CognitiveState;

public record Evidence(
    string EvidenceId,
    string AnalyzerName,
    string SourceFile,
    string RawDataJson,
    DateTime ObservedAt
);

public record Observation(
    string ObservationId,
    string EvidenceId,
    string Description,
    double Intensity,
    DateTime Timestamp
);

public record Fact(
    string FactId,
    string Name,
    string ValueJson,
    double Confidence,
    DateTime EstablishedAt
);

public record Belief(
    string BeliefId,
    string Proposition,
    double PriorProbability,
    double PosteriorProbability,
    double Confidence,
    DateTime LastUpdated
);

public record Goal(
    string GoalId,
    string Title,
    string Status, // Pending, Active, Completed, Failed
    DateTime CreatedAt
);

public record Decision(
    string DecisionId,
    string GoalId,
    string ChosenHypothesisId,
    double ExpectedUtility,
    string Rationale,
    DateTime DecidedAt
);

public record ExecutableAction(
    string ActionId,
    string PlanId,
    string ActionType, // WriteFile, Build, RunTests
    string TargetPath,
    string PayloadJson,
    bool IsReversible
);

public record ActionOutcome(
    string ActionId,
    bool IsSuccess,
    string LogOutput,
    double DurationMs,
    DateTime CompletedAt
);

public record ProvenanceEdge(
    string EdgeId,
    string SourceId,
    string TargetId,
    string Relation, // ProducedBy, SupportedBy, RejectedBy, TriggeredBy
    DateTime RecordedAt
);
