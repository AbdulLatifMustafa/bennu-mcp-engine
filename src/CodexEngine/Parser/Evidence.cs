using System;

namespace CodexEngine.Parser;

public enum EngineeringEvidenceType
{
    Declaration,
    Reference,
    Call,
    Type,
    Assignment,
    ControlFlow,
    Import,
    Taint,
    Runtime,
    McpExecution,
    McpResult,
    Connectivity
}

public enum McpExecutionStatus
{
    NOT_EXECUTED,
    REQUEST_REJECTED,
    TRANSPORT_FAILED,
    TOOL_NOT_FOUND,
    INPUT_INVALID,
    EXECUTION_FAILED,
    RESULT_INVALID,
    RESULT_PARTIAL,
    RESULT_VERIFIED
}

public abstract record EngineeringEvidence(
    string EvidenceId,
    EngineeringEvidenceType Type,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    ProvenanceNode? ProvenanceNode = null
);

public record DeclarationEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string SymbolName,
    SymbolKind SymbolKind,
    string? TypeAnnotation = null,
    ProvenanceNode? ProvenanceNode = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Declaration, SourceFile, Span, Provenance, ResolutionStatus, Confidence, ProvenanceNode);

public record ReferenceEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string ReferencingName,
    string TargetName,
    string ScopeId,
    ProvenanceNode? ProvenanceNode = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Reference, SourceFile, Span, Provenance, ResolutionStatus, Confidence, ProvenanceNode);

public record CallEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string CallerSymbolId,
    string CalleeName,
    int ArgumentsCount,
    ProvenanceNode? ProvenanceNode = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Call, SourceFile, Span, Provenance, ResolutionStatus, Confidence, ProvenanceNode);

public record TypeEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string SymbolName,
    string TypeName,
    ProvenanceNode? ProvenanceNode = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Type, SourceFile, Span, Provenance, ResolutionStatus, Confidence, ProvenanceNode);

public record AssignmentEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string LeftVariable,
    string RightExpression,
    ProvenanceNode? ProvenanceNode = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Assignment, SourceFile, Span, Provenance, ResolutionStatus, Confidence, ProvenanceNode);

public record ControlFlowEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string BlockType,
    string? ConditionText = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.ControlFlow, SourceFile, Span, Provenance, ResolutionStatus, Confidence);

public record ImportEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string ModulePath,
    string[] ImportedSymbols
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Import, SourceFile, Span, Provenance, ResolutionStatus, Confidence);

public record TaintEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string UntrustedOrigin,
    string FlowNodeId,
    string DataKind
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Taint, SourceFile, Span, Provenance, ResolutionStatus, Confidence);

public record RuntimeEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string Key,
    string Value
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Runtime, SourceFile, Span, Provenance, ResolutionStatus, Confidence);

public record McpExecutionEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string ExecutionId,
    string ServerName,
    string ToolName,
    string InputHash,
    bool InputSchemaValidation,
    DateTime StartTime,
    DateTime EndTime,
    double DurationMs,
    string TransportStatus,
    McpExecutionStatus ExecutionStatus,
    string RawResultHash,
    bool ResultSchemaValidation,
    string? Error = null
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.McpExecution, SourceFile, Span, Provenance, ResolutionStatus, Confidence);

public record McpResultEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string ExecutionId,
    string VerifiedData,
    string OutputHash
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.McpResult, SourceFile, Span, Provenance, ResolutionStatus, Confidence);

public record ConnectivityEvidence(
    string EvidenceId,
    string SourceFile,
    SourceSpan Span,
    string Provenance,
    ResolutionStatus ResolutionStatus,
    double Confidence,
    string ConnectionId,
    string SourceId,
    string TargetId,
    RelationStatus Status,
    string ConnectionType
) : EngineeringEvidence(EvidenceId, EngineeringEvidenceType.Connectivity, SourceFile, Span, Provenance, ResolutionStatus, Confidence);
