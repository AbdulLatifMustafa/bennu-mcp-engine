# LIVE SYSTEM CONNECTIVITY REPORT
**CodexEngine — Full Pipeline Audit**
Generated: 2026-07-26

---

## Audit Methodology

Each engine is classified across **five independent dimensions**. An engine registered in DI does NOT mean it is called. An engine that is called does NOT mean its output reaches the final result.

| Dimension | Meaning |
|---|---|
| **IMPLEMENTED** | Class exists in the codebase |
| **REGISTERED** | Added to DI container (AddSingleton) |
| **INVOKED** | Actually called inside ProcessFile() or a live code path |
| **DATA_CONNECTED** | Its output is stored/passed to the next layer or result object |
| **LIVE_VERIFIED** | Its output is readable via MCP resource/tool AND confirmed by integration test |

Status: checkmark = Yes  warning = Conditional/Partial  X = No

---

## Full Engine Matrix

| Engine | IMPLEMENTED | REGISTERED | INVOKED | DATA_CONNECTED | LIVE_VERIFIED |
|---|---|---|---|---|---|
| RoslynCodeAnalyzer | YES | YES | PARTIAL (.cs only) | YES - allStylePatterns, allSecurityFindings | YES - MCP analyze_file_deep |
| TreeSitterPolyglotAnalyzer | YES | YES | YES - All files | YES - allStylePatterns, allSecurityFindings | YES - MCP analyze_file_deep |
| DataFlowAnalyzer | YES | YES | YES | YES - dataFlowImpact in report | PARTIAL - In report, no dedicated MCP resource |
| CausalInferenceEngine | YES | YES | YES - RecordObservation + EvaluateCausalEffect | YES - causalCheck in report | YES - MCP get_causal_effects |
| AnomalyDetector | YES | YES | YES | YES - anomalies list in report | PARTIAL - In report, no dedicated MCP resource |
| SymbolicConstraintVerifier | YES | YES | PARTIAL (.cs only) | YES - constraintResult in report | PARTIAL - In report, no dedicated MCP resource |
| SelfAttentionEngine | YES | YES | PARTIAL (only if style patterns > 0) | YES - attentionResult in report | PARTIAL - In report, no dedicated MCP resource |
| BayesianBeliefRevisionEngine | YES | YES | YES - Per pattern loop | YES - bayesianUpdates in report | PARTIAL - In report, no dedicated MCP resource |
| EpisodicWorkingMemory | YES | YES | YES - PushWorkingContext | YES - workingSnapshot in report | YES - MCP get_episodic_memory |
| MetaLearningAdapter | YES | YES | PARTIAL (only if style patterns > 0) | YES - metaResult in report | PARTIAL - In report, no dedicated MCP resource |
| MultiAgentCommitteeReasoner | YES | YES | YES - EvaluateProposal | YES - committeeResult in report | YES - MCP committee_vote |
| HierarchicalTaskPlanner | YES | YES | YES - CreatePlan | YES - taskPlan in report | PARTIAL - In report, no dedicated MCP resource |
| IntentRecognizer | YES | YES | YES - ClassifyIntent | YES - intentResult in report, gates GoalPlanManager | PARTIAL - In report, no dedicated MCP resource |
| LocalVectorSemanticCache | YES | YES | YES - Store(filePath) | PARTIAL - Stored, output not surfaced in report | NO - Not exposed via MCP |
| ThompsonSamplingLearner | YES | YES | PARTIAL (only if Bayesian updates > 0) | PARTIAL - Guides selection, not in report | NO - Not exposed via MCP |
| TendencyStore | YES | YES | YES - Observe + GetTendencyProfile | YES - devProfile in report | YES - MCP get_tendency_profile |
| TemporalPatternMiner | YES | YES | YES - RecordSessionSequence + MinePatterns | YES - temporalCheck in report | YES - MCP mine_workflow_patterns |
| CognitiveBlackboard | YES | YES | PARTIAL (_blackboard != null guard) | PARTIAL - AddEvidence called, not in report | NO - Not exposed via MCP |
| GoalPlanManager | YES | YES | PARTIAL (only if intent contains Optimization) | PARTIAL - Fire-and-forget async, not in report | NO - Not exposed via MCP |
| EngineeringCognitiveCore | YES | YES | PARTIAL (_cognitiveCore != null guard) | YES - cognitiveVerdict in report + KnowledgeGraph | YES - MCP cognitive://verdicts (E2E tested) |
| CodeGraphAnalyzer | YES | YES | NO - Injected but NEVER called in ProcessFile | NO | NO |
| CognitiveReasoningEngine | YES | YES | NO - ORPHANED singleton, never called | NO | NO |
| GitDiffInspector | YES | YES | NO - Not in pipeline (GitWatcher only) | NO | NO - Pipeline path |
| SnapshotManager | YES | YES | NO - Not in pipeline (FileWatcher only) | NO | NO - Pipeline path |
| CascadeRefactoringSimulator | YES | YES | NO - Not in pipeline | NO | PARTIAL - MCP simulate_refactoring_cascade (direct call) |
| BidirectionalPredictiveCoder | YES | YES | NO - ORPHANED singleton, never called | NO | NO |
| ContrastiveLearningEngine | YES | YES | NO - ORPHANED singleton, never called | NO | NO |
| MarkovBehavior | YES | YES | NO - Not in pipeline (FileWatcher only) | NO | NO - Pipeline path |

---

## Critical Findings

### CATEGORY A — REGISTERED but NEVER INVOKED in any live pipeline path

These engines consume DI container slots and RAM but produce zero analytical value during file analysis:

| Engine | Registered In | Status |
|---|---|---|
| CognitiveReasoningEngine | Program.cs:104 | ORPHANED - never used |
| CodeGraphAnalyzer | Program.cs:106 | Injected into pipeline constructor but NEVER called in ProcessFile |
| BidirectionalPredictiveCoder | Program.cs:111 | ORPHANED - never used |
| ContrastiveLearningEngine | Program.cs:112 | ORPHANED - never used |

### CATEGORY B — INVOKED but DATA NOT CONNECTED to MCP

These engines run inside ProcessFile and produce results, but their output is NOT accessible through any MCP resource or tool:

| Engine | Gap |
|---|---|
| LocalVectorSemanticCache | Output not surfaced to any MCP endpoint |
| ThompsonSamplingLearner | Guides preference selection but result not serialized to report or MCP |
| CognitiveBlackboard | Evidence added, but blackboard state not exposed via MCP |
| GoalPlanManager | Fire-and-forget async task — result lost, not in report |

### CATEGORY C — CONDITIONAL INVOCATION (Guards reduce coverage)

| Engine | Guard Condition |
|---|---|
| RoslynCodeAnalyzer | Only called for .cs files |
| SymbolicConstraintVerifier | Only called for .cs files |
| SelfAttentionEngine | Only called if allStylePatterns.Count > 0 |
| MetaLearningAdapter | Only called if allStylePatterns.Count > 0 |
| ThompsonSamplingLearner | Only called if bayesianUpdates.Count > 0 |
| GoalPlanManager | Only called if intent contains Optimization |
| EngineeringCognitiveCore | Nullable guard: only called if injected (_cognitiveCore != null) |

### CATEGORY D — FULLY LIVE VERIFIED (E2E Proven)

| Engine | Test | MCP Endpoint |
|---|---|---|
| EngineeringCognitiveCore | CognitiveMutationPropagationTests + CognitiveEndToEndTests | cognitive://verdicts |
| CausalInferenceEngine | Unit + Integration | get_causal_effects |
| EpisodicWorkingMemory | Unit + Integration | get_episodic_memory |
| TendencyStore | Unit + Integration | get_tendency_profile |
| MultiAgentCommitteeReasoner | Unit + Integration | committee_vote |
| TemporalPatternMiner | Unit + Integration | mine_workflow_patterns |

---

## Mutation Propagation Test Result

Test: CognitiveMutationPropagationTests.FileMutation_InvalidatesStaleEvidence_PropagatesNewStateToMcp

Flow Verified:
  File Version A: Main() -> Helper()          -> MCP: Helper = PROBABLE        PASS
  File Version B: Main() -> UnknownFunction()
    InvalidateFile(filePath) called            -> Old evidence cleared           PASS
    New analysis runs                          -> KnowledgeGraph updated         PASS
    Helper NOT in MCP B                        -> Stale cache invalidated        PASS
    UnknownFunction in MCP B = UNPROVEN        -> New live reality served        PASS
  MCP_A != MCP_B                              -> Proven non-stale               PASS
  MCP_B == KnowledgeGraph (live singleton)    -> Proven data integrity          PASS

All 269 tests passed.

---

## Recommended Next Actions

### Priority 1 — Remove Orphaned Singletons (Category A)
Remove CognitiveReasoningEngine, BidirectionalPredictiveCoder, and ContrastiveLearningEngine
from Program.cs unless there is a planned usage, to prevent architectural confusion.

### Priority 2 — Wire CodeGraphAnalyzer into ProcessFile
CodeGraphAnalyzer is injected into the pipeline constructor but never called.
Wire it into ProcessFile and write its output into UnifiedIntelligenceReport.

### Priority 3 — Expose CognitiveBlackboard via MCP
The blackboard accumulates all evidence, observations, and provenance edges.
Expose it as a cognitive://blackboard MCP resource.

### Priority 4 — Runtime Reality Correlation (Next Phase)
  Static Verdict (Cognitive Core)
         DOWN
  MCP Tool Invocation (Real Execution)
         DOWN
  Observed Runtime Result
         DOWN
  Reality Correlation Engine
         DOWN
  Final Verified Engineering Verdict

This closes the loop between what the engine predicts and what actually executes.
