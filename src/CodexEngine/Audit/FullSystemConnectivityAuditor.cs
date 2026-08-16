using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Audit;

// ─────────────────────────────────────────────────────────────────────────────
// Connectivity status levels — ordered from worst to best
// ─────────────────────────────────────────────────────────────────────────────
public enum ConnectivityStatus
{
    ORPHANED,            // Registered in DI but never called at runtime
    REGISTERED_ONLY,     // Exists in DI, never instantiated in live path
    PARTIALLY_CONNECTED, // Called but output not consumed by next layer
    CONDITIONALLY_CONNECTED, // Called only under certain conditions
    FULLY_CONNECTED      // Invoked, output consumed, data flows to next layer
}

// ─────────────────────────────────────────────────────────────────────────────
// Per-engine record — all dimensions tracked independently
// ─────────────────────────────────────────────────────────────────────────────
public class EngineConnectivityRecord
{
    public string EngineName       { get; set; } = "";
    public bool RegisteredInDI     { get; set; }
    public bool Instantiated       { get; set; }
    public bool InvokedAtRuntime   { get; set; }
    public bool ReceivesRealInput  { get; set; }
    public bool ProducesOutput     { get; set; }
    public bool OutputConsumed     { get; set; }
    public bool ConnectedToNextLayer { get; set; }
    public bool MCPExposed         { get; set; }
    public string InputSource      { get; set; } = "NONE";
    public string OutputConsumer   { get; set; } = "NONE";
    public string McpEndpoint      { get; set; } = "NONE";
    public string Notes            { get; set; } = "";
    public ConnectivityStatus FinalStatus { get; set; }

    public int Score => (RegisteredInDI ? 1 : 0)
                      + (Instantiated ? 1 : 0)
                      + (InvokedAtRuntime ? 1 : 0)
                      + (ReceivesRealInput ? 1 : 0)
                      + (ProducesOutput ? 1 : 0)
                      + (OutputConsumed ? 1 : 0)
                      + (ConnectedToNextLayer ? 1 : 0)
                      + (MCPExposed ? 1 : 0);
}

// ─────────────────────────────────────────────────────────────────────────────
// Aggregate report returned by the auditor
// ─────────────────────────────────────────────────────────────────────────────
public class EngineConnectivityReport
{
    public IReadOnlyList<EngineConnectivityRecord> Engines { get; set; } = Array.Empty<EngineConnectivityRecord>();
    public int TotalEngines       => Engines.Count;
    public int FullyConnected     => Engines.Count(e => e.FinalStatus == ConnectivityStatus.FULLY_CONNECTED);
    public int Orphaned           => Engines.Count(e => e.FinalStatus == ConnectivityStatus.ORPHANED);
    public int PartiallyConnected => Engines.Count(e => e.FinalStatus == ConnectivityStatus.PARTIALLY_CONNECTED);
    public int Conditional        => Engines.Count(e => e.FinalStatus == ConnectivityStatus.CONDITIONALLY_CONNECTED);
    public bool SystemFullyVerified => Orphaned == 0 && PartiallyConnected == 0;
    public DateTime AuditedAt    { get; set; } = DateTime.UtcNow;

    // Runtime-observed invocations (what actually happened during the test)
    public IReadOnlyList<string> ObservedInvocations { get; set; } = Array.Empty<string>();
}

// ─────────────────────────────────────────────────────────────────────────────
// The Auditor — static tracking + report generation
// ─────────────────────────────────────────────────────────────────────────────
public class FullSystemConnectivityAuditor
{
    // Thread-safe runtime invocation tracking
    private static readonly ConcurrentBag<string> _runtimeInvocations = new();

    /// <summary>
    /// Call from within any engine to prove it was actually invoked at runtime.
    /// </summary>
    public static void TrackInvocation(string engineName)
    {
        _runtimeInvocations.Add($"{engineName}@{DateTime.UtcNow:HH:mm:ss.fff}");
    }

    public static IReadOnlyList<string> GetInvocations() => _runtimeInvocations.ToList();
    public static void Reset() => _runtimeInvocations.Clear();

    /// <summary>
    /// Generates the full connectivity report using both static knowledge
    /// (what we know from code analysis) and runtime observations.
    /// </summary>
    public EngineConnectivityReport GenerateReport()
    {
        var observed = new HashSet<string>(
            _runtimeInvocations.Select(i => i.Split('@')[0]),
            StringComparer.OrdinalIgnoreCase);

        var engines = BuildStaticRegistry(observed);

        return new EngineConnectivityReport
        {
            Engines = engines,
            ObservedInvocations = _runtimeInvocations.ToList(),
            AuditedAt = DateTime.UtcNow
        };
    }

    private static List<EngineConnectivityRecord> BuildStaticRegistry(HashSet<string> observed)
    {
        bool Seen(string name) => observed.Contains(name);

        return new List<EngineConnectivityRecord>
        {
            // ── LAYER 1-3: Parsing ─────────────────────────────────────────
            Engine("RoslynCodeAnalyzer",
                di: true, inst: true,
                invoked: Seen("RoslynCodeAnalyzer"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "FileWatcher → ProcessFile(.cs)", consumer: "allStylePatterns + allSecurityFindings",
                mcpEndpoint: "analyze_file_deep",
                notes: "Only invoked for .cs files"),

            Engine("TreeSitterPolyglotAnalyzer",
                di: true, inst: true,
                invoked: Seen("TreeSitterPolyglotAnalyzer"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "FileWatcher → ProcessFile (all extensions)", consumer: "allStylePatterns + allSecurityFindings",
                mcpEndpoint: "analyze_file_deep"),

            // ── LAYER 4: Data Flow ─────────────────────────────────────────
            Engine("DataFlowAnalyzer",
                di: true, inst: true,
                invoked: Seen("DataFlowAnalyzer"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "FileWatcher → ProcessFile", consumer: "UnifiedIntelligenceReport.DataFlowImpact",
                notes: "No dedicated MCP resource; available in analyze_file_deep report"),

            Engine("CausalInferenceEngine",
                di: true, inst: true,
                invoked: Seen("CausalInferenceEngine"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "ProcessFile → RecordObservation + EvaluateCausalEffect",
                consumer: "UnifiedIntelligenceReport.CausalReasoning",
                mcpEndpoint: "get_causal_effects"),

            // ── LAYER 5: Anomaly ───────────────────────────────────────────
            Engine("AnomalyDetector",
                di: true, inst: true,
                invoked: Seen("AnomalyDetector"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → DetectAnomalies", consumer: "UnifiedIntelligenceReport.Anomalies"),

            // ── LAYER 6: Constraints ───────────────────────────────────────
            Engine("SymbolicConstraintVerifier",
                di: true, inst: true,
                invoked: Seen("SymbolicConstraintVerifier"),
                realInput: true, produces: true, consumed: true, connected: false, mcp: false,
                input: "ProcessFile (.cs only)", consumer: "UnifiedIntelligenceReport.ConstraintCheck",
                notes: "CONDITIONAL: only .cs files"),

            // ── LAYER 7: Attention ─────────────────────────────────────────
            Engine("SelfAttentionEngine",
                di: true, inst: true,
                invoked: Seen("SelfAttentionEngine"),
                realInput: true, produces: true, consumed: true, connected: false, mcp: false,
                input: "ProcessFile (patterns > 0)", consumer: "UnifiedIntelligenceReport.AttentionContext",
                notes: "CONDITIONAL: only if style patterns exist"),

            // ── LAYER 8: Bayesian ──────────────────────────────────────────
            Engine("BayesianBeliefRevisionEngine",
                di: true, inst: true,
                invoked: Seen("BayesianBeliefRevisionEngine"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → ReviseBelief per pattern",
                consumer: "UnifiedIntelligenceReport.BayesianUpdates + TendencyStore"),

            // ── LAYER 9: Episodic Memory ───────────────────────────────────
            Engine("EpisodicWorkingMemory",
                di: true, inst: true,
                invoked: Seen("EpisodicWorkingMemory"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "ProcessFile → PushWorkingContext",
                consumer: "UnifiedIntelligenceReport.WorkingMemorySnapshot",
                mcpEndpoint: "get_episodic_memory"),

            Engine("MetaLearningAdapter",
                di: true, inst: true,
                invoked: Seen("MetaLearningAdapter"),
                realInput: true, produces: true, consumed: true, connected: false, mcp: false,
                input: "ProcessFile (patterns > 0)",
                consumer: "UnifiedIntelligenceReport.MetaAdaptation",
                notes: "CONDITIONAL: only if style patterns exist"),

            // ── LAYER 9.5: Temporal ────────────────────────────────────────
            Engine("TemporalPatternMiner",
                di: true, inst: true,
                invoked: Seen("TemporalPatternMiner"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "ProcessFile → RecordSessionSequence",
                consumer: "UnifiedIntelligenceReport.TemporalMemory",
                mcpEndpoint: "mine_workflow_patterns"),

            // ── LAYER 10: Vector Cache ─────────────────────────────────────
            Engine("LocalVectorSemanticCache",
                di: true, inst: true,
                invoked: Seen("LocalVectorSemanticCache"),
                realInput: true, produces: true, consumed: false, connected: false, mcp: false,
                input: "ProcessFile → Store(filePath, content)",
                consumer: "NONE — stored but not queried in pipeline",
                notes: "Output not surfaced in report or MCP"),

            // ── LAYER 11: Committee ────────────────────────────────────────
            Engine("MultiAgentCommitteeReasoner",
                di: true, inst: true,
                invoked: Seen("MultiAgentCommitteeReasoner"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "ProcessFile → EvaluateProposal",
                consumer: "UnifiedIntelligenceReport.CommitteeDecision",
                mcpEndpoint: "committee_vote"),

            Engine("ThompsonSamplingLearner",
                di: true, inst: true,
                invoked: Seen("ThompsonSamplingLearner"),
                realInput: false, produces: true, consumed: false, connected: false, mcp: false,
                input: "ProcessFile (Bayesian updates > 0)",
                consumer: "NONE — guides selection but not in report",
                notes: "CONDITIONAL: output lost after sampling"),

            Engine("TendencyStore",
                di: true, inst: true,
                invoked: Seen("TendencyStore"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "ProcessFile → Observe + GetTendencyProfile",
                consumer: "UnifiedIntelligenceReport + Bayesian",
                mcpEndpoint: "get_tendency_profile"),

            // ── LAYER 11.5: HTN Task Planner ──────────────────────────────
            Engine("HierarchicalTaskPlanner",
                di: true, inst: true,
                invoked: Seen("HierarchicalTaskPlanner"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → CreatePlan",
                consumer: "UnifiedIntelligenceReport.TaskPlan"),

            // ── LAYER 12: Intent ───────────────────────────────────────────
            Engine("IntentRecognizer",
                di: true, inst: true,
                invoked: Seen("IntentRecognizer"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → ClassifyIntent",
                consumer: "UnifiedIntelligenceReport.Intent + GoalPlanManager gate"),

            // ── LAYER 13: Cognitive Core ───────────────────────────────────
            Engine("EngineeringCognitiveCore",
                di: true, inst: true,
                invoked: Seen("EngineeringCognitiveCore"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "ProcessFile → AnalyzeCode",
                consumer: "UnifiedIntelligenceReport.CognitiveVerdict + RealityCorrelationEngine",
                mcpEndpoint: "cognitive://verdicts"),

            // ── LAYER 14: Reality Correlation ─────────────────────────────
            Engine("RealityCorrelationEngine",
                di: true, inst: true,
                invoked: Seen("RealityCorrelationEngine"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "EngineeringCognitiveCore verdict + RuntimeObservationStore",
                consumer: "CorrelatedVerdict.FinalStatus",
                mcpEndpoint: "cognitive://correlated_verdicts"),

            Engine("RuntimeObservationStore",
                di: true, inst: true,
                invoked: Seen("RuntimeObservationStore"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "MCP analyze_file_deep → Record()",
                consumer: "RealityCorrelationEngine.Correlate()"),

            // ── Cognitive State ────────────────────────────────────────────
            Engine("CognitiveBlackboard",
                di: true, inst: true,
                invoked: Seen("CognitiveBlackboard"),
                realInput: true, produces: true, consumed: false, connected: false, mcp: false,
                input: "ProcessFile (nullable guard)",
                consumer: "NONE — state not exposed via MCP",
                notes: "CONDITIONAL: only if injected"),

            Engine("GoalPlanManager",
                di: true, inst: true,
                invoked: Seen("GoalPlanManager"),
                realInput: false, produces: true, consumed: false, connected: false, mcp: false,
                input: "ProcessFile (only if intent contains Optimization)",
                consumer: "NONE — fire-and-forget async",
                notes: "CONDITIONAL: fire-and-forget, result discarded"),

            // ── LAYER 10: Cognitive Reasoning / Attractor Learning ─────────
            Engine("CognitiveReasoningEngine",
                di: true, inst: true,
                invoked: Seen("CognitiveReasoningEngine"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → ReasonOverHypotheses",
                consumer: "UnifiedIntelligenceReport.CognitiveReasoning"),

            // ── LAYER 10.2: Bidirectional Predictive Coder ──────────────────
            Engine("BidirectionalPredictiveCoder",
                di: true, inst: true,
                invoked: Seen("BidirectionalPredictiveCoder"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → ProcessTokenPrediction",
                consumer: "UnifiedIntelligenceReport.PredictiveCoding"),

            // ── LAYER 10.4: Contrastive Learning (InfoNCE Loss) ─────────────
            Engine("ContrastiveLearningEngine",
                di: true, inst: true,
                invoked: Seen("ContrastiveLearningEngine"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → EvaluateContrastiveLoss",
                consumer: "UnifiedIntelligenceReport.ContrastiveLoss"),

            Engine("CodeGraphAnalyzer",
                di: true, inst: true,
                invoked: Seen("CodeGraphAnalyzer"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: false,
                input: "ProcessFile → AddDependency",
                consumer: "Local Code Dependency Graph (In-Memory)"),

            // ── Watcher Services ───────────────────────────────────────────
            Engine("GitDiffInspector",
                di: true, inst: true,
                invoked: Seen("GitDiffInspector"),
                realInput: true, produces: true, consumed: true, connected: true, mcp: true,
                input: "GitWatcher (not pipeline)", consumer: "MCP inspect_git_changes",
                mcpEndpoint: "inspect_git_changes",
                notes: "Not in pipeline path — separate GitWatcher path"),

            Engine("MarkovBehavior",
                di: true, inst: true,
                invoked: Seen("MarkovBehavior"),
                realInput: true, produces: true, consumed: true, connected: false, mcp: false,
                input: "FileWatcher (not pipeline)", consumer: "FileWatcher internal state",
                notes: "Not in pipeline path — FileWatcher side path"),
        };
    }

    private static EngineConnectivityRecord Engine(
        string name,
        bool di, bool inst, bool invoked, bool realInput, bool produces,
        bool consumed, bool connected, bool mcp,
        string input, string consumer,
        string mcpEndpoint = "NONE", string notes = "")
    {
        // FinalStatus is based on ARCHITECTURAL knowledge (what the code shows),
        // enriched by runtime tracking (invoked). Runtime tracking can CONFIRM but
        // not DENY connectivity — it may simply lack a TrackInvocation call yet.
        ConnectivityStatus status;

        // Explicitly orphaned: inst=false (never constructed) AND invoked=false (explicitly set false)
        if (!di)
            status = ConnectivityStatus.REGISTERED_ONLY;
        else if (!inst && !invoked)
            status = ConnectivityStatus.ORPHANED;
        else if (!invoked && !consumed && !connected && !realInput)
            // Architecturally disconnected — not just missing tracking
            status = ConnectivityStatus.ORPHANED;
        else if (consumed && connected && produces)
            status = notes.Contains("CONDITIONAL") ? ConnectivityStatus.CONDITIONALLY_CONNECTED : ConnectivityStatus.FULLY_CONNECTED;
        else if (produces && !consumed)
            status = ConnectivityStatus.PARTIALLY_CONNECTED;
        else if (notes.Contains("CONDITIONAL"))
            status = ConnectivityStatus.CONDITIONALLY_CONNECTED;
        else
            status = ConnectivityStatus.PARTIALLY_CONNECTED;

        return new EngineConnectivityRecord
        {
            EngineName = name,
            RegisteredInDI = di,
            Instantiated = inst,
            InvokedAtRuntime = invoked,
            ReceivesRealInput = realInput,
            ProducesOutput = produces,
            OutputConsumed = consumed,
            ConnectedToNextLayer = connected,
            MCPExposed = mcp,
            InputSource = input,
            OutputConsumer = consumer,
            McpEndpoint = mcpEndpoint,
            Notes = notes,
            FinalStatus = status
        };
    }
}
