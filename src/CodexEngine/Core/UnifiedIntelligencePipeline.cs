using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;
using Microsoft.Data.Sqlite;

namespace CodexEngine.Core;

/// <summary>
/// Full deep analysis result produced by the Unified Intelligence Pipeline over a single file event.
/// </summary>
public record UnifiedIntelligenceReport(
    string FilePath,
    string Scope,
    // Layer 1-3: Tree-sitter AST
    IReadOnlyList<string> DetectedStylePatterns,
    IReadOnlyList<SecurityFinding> SecurityFindings,
    // Layer 1.5: Universal Semantic Enrichment (all languages)
    SemanticEnrichment? SemanticEnrichment,
    // Layer 4: Data Flow
    CausalChain? DataFlowImpact,
    // Layer 4.5: Causal Reasoning
    CausalEffectResult? CausalReasoning,
    // Layer 5: Anomaly Detection
    IReadOnlyList<AnomalyResult> Anomalies,
    // Layer 6: Symbolic Constraints
    ConstraintVerificationResult? ConstraintCheck,
    // Layer 7: Cognitive Reasoning
    AttentionResult? AttentionContext,
    // Layer 8: Bayesian Belief Update (Knowledge Model - Fact/Belief/Evidence)
    IReadOnlyList<BayesianBeliefResult> BayesianUpdates,
    // Layer 8.5: Thompson Sampling
    ThompsonSamplingResult? ThompsonSampling,
    // Layer 9: Episodic Memory Push
    IReadOnlyList<WorkingContextItem> WorkingMemorySnapshot,
    // Layer 9.5: Temporal Memory (Project History Sequences)
    TemporalMiningResult? TemporalMemory,
    // Layer 10: Meta-Learning
    MetaAdaptationResult? MetaAdaptation,
    // Layer 11: Committee Decision
    CommitteeDecisionResult? CommitteeDecision,
    // Layer 11.5: Decision Engine (HTN Action Plan)
    HierarchicalPlanResult? TaskPlan,
    // Layer 12: Intent
    IntentRecognitionResult? Intent,
    // Layer 13: Engineering Cognitive Core Verdict
    EngineeringVerdict? CognitiveVerdict,
    // Candidate hypotheses & predictive coding extensions
    CognitiveReasoningResult? CognitiveReasoning,
    PredictiveCodingResult? PredictiveCoding,
    ContrastiveLossResult? ContrastiveLoss,
    DateTime ProcessedAt
);

/// <summary>
/// Token-optimized compact report for fast / low-context LLM models.
/// </summary>
public record CompactIntelligenceReport(
    string FilePath,
    string Scope,
    int SecurityFindingsCount,
    IReadOnlyList<SecurityFinding> TopSecurityFindings,
    IReadOnlyList<string> StylePatterns,
    double? DataFlowRiskScore,
    string? CommitteeVerdict,
    string? IntentName,
    int DeclaredSymbolsCount,
    double AnalysisConfidence,
    DateTime Timestamp
);

/// <summary>
/// Central Unified Intelligence Pipeline orchestrating all 12 intelligence layers over every file event.
/// Design rationale: Ensures every module's output feeds into the next layer creating a true end-to-end cognitive analysis chain.
/// </summary>
public partial class UnifiedIntelligencePipeline
{
    private readonly RoslynCodeAnalyzer _roslynAnalyzer;
    private readonly TreeSitterPolyglotAnalyzer _polyglotAnalyzer;
    private readonly DataFlowAnalyzer _dataFlowAnalyzer;
    private readonly AnomalyDetector _anomalyDetector;
    private readonly SymbolicConstraintVerifier _constraintVerifier;
    private readonly SelfAttentionEngine _attentionEngine;
    private readonly BayesianBeliefRevisionEngine _bayesianEngine;
    private readonly EpisodicWorkingMemory _episodicMemory;
    private readonly MetaLearningAdapter _metaLearner;
    private readonly MultiAgentCommitteeReasoner _committee;
    private readonly IntentRecognizer _intentRecognizer;
    private readonly TendencyStore _tendencyStore;
    private readonly LocalVectorSemanticCache _vectorCache;
    private readonly ThompsonSamplingLearner _thompsonSampler;
    private readonly CodeGraphAnalyzer _codeGraph;
    private readonly CausalInferenceEngine _causalEngine;
    private readonly TemporalPatternMiner _temporalMiner;
    private readonly HierarchicalTaskPlanner _taskPlanner;
    private readonly CognitiveBlackboard? _blackboard;
    private readonly GoalPlanManager? _planManager;
    private readonly WriteBatcher? _writeBatcher;
    private readonly Database? _database;
    private readonly string _projectPath;
    private readonly EngineeringCognitiveCore? _cognitiveCore;
    private readonly CognitiveReasoningEngine _cognitiveReasoningEngine;
    private readonly BidirectionalPredictiveCoder _predictiveCoder;
    private readonly ContrastiveLearningEngine _contrastiveLearner;
    private readonly PerformanceVerifier _performanceVerifier;
    private readonly CognitiveBlackboardBridge? _blackboardBridge;
    private readonly IntelligentFixer _intelligentFixer;

    public UnifiedIntelligencePipeline(
        RoslynCodeAnalyzer roslynAnalyzer,
        TreeSitterPolyglotAnalyzer polyglotAnalyzer,
        DataFlowAnalyzer dataFlowAnalyzer,
        AnomalyDetector anomalyDetector,
        SymbolicConstraintVerifier constraintVerifier,
        SelfAttentionEngine attentionEngine,
        BayesianBeliefRevisionEngine bayesianEngine,
        EpisodicWorkingMemory episodicMemory,
        MetaLearningAdapter metaLearner,
        MultiAgentCommitteeReasoner committee,
        IntentRecognizer intentRecognizer,
        TendencyStore tendencyStore,
        LocalVectorSemanticCache vectorCache,
        ThompsonSamplingLearner thompsonSampler,
        CodeGraphAnalyzer codeGraph,
        WriteBatcher? writeBatcher = null,
        string projectPath = "",
        Database? database = null,
        CausalInferenceEngine? causalEngine = null,
        TemporalPatternMiner? temporalMiner = null,
        HierarchicalTaskPlanner? taskPlanner = null,
        CognitiveBlackboard? blackboard = null,
        GoalPlanManager? planManager = null,
        EngineeringCognitiveCore? cognitiveCore = null,
        CognitiveReasoningEngine? cognitiveReasoningEngine = null,
        BidirectionalPredictiveCoder? predictiveCoder = null,
        ContrastiveLearningEngine? contrastiveLearner = null,
        PerformanceVerifier? performanceVerifier = null,
        CognitiveBlackboardBridge? blackboardBridge = null,
        IntelligentFixer? intelligentFixer = null)
    {
        _roslynAnalyzer = roslynAnalyzer ?? throw new ArgumentNullException(nameof(roslynAnalyzer));
        _polyglotAnalyzer = polyglotAnalyzer ?? throw new ArgumentNullException(nameof(polyglotAnalyzer));
        _dataFlowAnalyzer = dataFlowAnalyzer ?? throw new ArgumentNullException(nameof(dataFlowAnalyzer));
        _anomalyDetector = anomalyDetector ?? throw new ArgumentNullException(nameof(anomalyDetector));
        _constraintVerifier = constraintVerifier ?? throw new ArgumentNullException(nameof(constraintVerifier));
        _attentionEngine = attentionEngine ?? throw new ArgumentNullException(nameof(attentionEngine));
        _bayesianEngine = bayesianEngine ?? throw new ArgumentNullException(nameof(bayesianEngine));
        _episodicMemory = episodicMemory ?? throw new ArgumentNullException(nameof(episodicMemory));
        _metaLearner = metaLearner ?? throw new ArgumentNullException(nameof(metaLearner));
        
        _committee = committee ?? throw new ArgumentNullException(nameof(committee));
        _intentRecognizer = intentRecognizer ?? throw new ArgumentNullException(nameof(intentRecognizer));
        _tendencyStore = tendencyStore ?? throw new ArgumentNullException(nameof(tendencyStore));
        _vectorCache = vectorCache ?? throw new ArgumentNullException(nameof(vectorCache));
        _thompsonSampler = thompsonSampler ?? throw new ArgumentNullException(nameof(thompsonSampler));
        _codeGraph = codeGraph ?? throw new ArgumentNullException(nameof(codeGraph));
        
        _causalEngine = causalEngine ?? new CausalInferenceEngine(writeBatcher);
        _temporalMiner = temporalMiner ?? new TemporalPatternMiner(writeBatcher);
        _taskPlanner = taskPlanner ?? new HierarchicalTaskPlanner();
        _blackboard = blackboard;
        _planManager = planManager;
        _writeBatcher = writeBatcher;
        _database = database;
        _projectPath = string.IsNullOrWhiteSpace(projectPath) ? Directory.GetCurrentDirectory() : projectPath;
        _cognitiveCore = cognitiveCore;
        _cognitiveReasoningEngine = cognitiveReasoningEngine ?? new CognitiveReasoningEngine();
        _predictiveCoder = predictiveCoder ?? new BidirectionalPredictiveCoder();
        _contrastiveLearner = contrastiveLearner ?? new ContrastiveLearningEngine();
        _performanceVerifier = performanceVerifier ?? new PerformanceVerifier();
        _blackboardBridge = blackboardBridge ?? (blackboard != null ? new CognitiveBlackboardBridge(blackboard) : null);
        _intelligentFixer = intelligentFixer ?? new IntelligentFixer(tendencyStore);
    }

    /// <summary>
    /// Runs all 12 intelligence layers sequentially over a changed file and returns a unified analysis report.
    /// Each layer's output feeds the next, creating a true cognitive analysis chain.
    /// </summary>
    public UnifiedIntelligenceReport ProcessFile(string filePath, string codeContent, string scope)
    {
        return ParallelismThrottler.ExecuteThrottled(() =>
            _performanceVerifier.Audit(filePath, () => ProcessFileInternal(filePath, codeContent, scope)));
    }

    private UnifiedIntelligenceReport ProcessFileInternal(string filePath, string codeContent, string scope)
    {
        if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(codeContent))
        {
            return EmptyReport(filePath, scope);
        }

        // Performance Optimization: Sample head and tail for massive generated files (>450KB) to prevent analysis timeouts (>30s)
        if (codeContent.Length > 450_000)
        {
            EngineLogStream.Log($"[LARGE FILE OPTIMIZATION] File size ({codeContent.Length / 1024} KB) exceeds 450KB threshold. Sampling head and tail for fast analysis.");
            codeContent = string.Concat(codeContent.AsSpan(0, 200_000), "\n/* [TRUNCATED FOR ANALYSIS PERFORMANCE] */\n", codeContent.AsSpan(codeContent.Length - 200_000));
        }

        string contentHash = ShortHasher.ComputeShortHash(codeContent);
        var cached = TryGetCachedReport(filePath, contentHash, scope);
        if (cached != null)
        {
            EngineLogStream.Log($"[CACHE HIT] Skipping 12-layer analysis for '{Path.GetFileName(filePath)}' — hash unchanged ({contentHash}).");
            return cached;
        }

        RunIncrementalGraphInvalidation(filePath);
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        string fileName = Path.GetFileName(filePath);

        RunSyntaxValidation(ext, fileName, codeContent);
        EngineLogStream.Log($"Processing '{fileName}' through 12 Intelligence Layers...");
        RunConnectivityAuditor();

        var polyglotResult = RunLayers1to3(filePath, codeContent);
        var allStylePatterns = polyglotResult?.StylePatterns ?? Array.Empty<string>();
        var allSecurityFindings = polyglotResult?.SecurityFindings ?? Array.Empty<SecurityFinding>();
        var semanticEnrichment = polyglotResult?.SemanticEnrichment;

        EngineLogStream.Log($"Layer 1-3 (AST/Polyglot): {allStylePatterns.Count} style patterns, {allSecurityFindings.Count} security findings, semantic={semanticEnrichment?.TotalNamedSymbols ?? 0} symbols.");

        var dataFlowImpact = RunLayer4DataFlow(filePath, codeContent);
        var causalCheck = RunLayer45CausalReasoning(fileName, scope, allSecurityFindings);
        var anomalies = RunLayer5AnomalyDetection(codeContent);
        var constraintResult = RunLayer6Constraints(ext, filePath, codeContent);
        var attentionResult = RunLayer7Attention(allStylePatterns);
        var bayesianUpdates = RunLayer8Bayesian(allStylePatterns, scope);
        var thompsonResult = RunLayer85Thompson(scope);
        var workingSnapshot = RunLayer9Episodic(filePath, contentHash, allStylePatterns, allSecurityFindings);
        var temporalCheck = RunLayer95Temporal(workingSnapshot);
        var metaResult = RunLayer10Meta(allStylePatterns, scope);
        var contrastiveLossRes = RunLayer102Contrastive(metaResult, scope, allStylePatterns);
        RunLayer105IntelligentFixer(filePath, codeContent, metaResult, scope);
        var committeeResult = RunLayer11Committee(filePath, codeContent, contrastiveLossRes);
        var taskPlan = RunLayer115HTN(fileName, filePath, thompsonResult);
        var intentResult = RunLayer12Intent(allStylePatterns, allSecurityFindings, codeContent);
        RunCodeGraphAuditor();
        var cognitiveReasoningRes = RunCognitiveReasoning(codeContent, allStylePatterns, scope);
        var predictiveCodingRes = RunPredictiveCoder(codeContent);
        RunVectorCacheStore(filePath, codeContent);

        var now = DateTime.UtcNow;
        RunBlackboardWrite(filePath, fileName, contentHash, dataFlowImpact, now);
        RunPlanManagerTrigger(fileName, intentResult, now);
        var cognitiveVerdict = RunLayer13CognitiveCore(filePath, ext, codeContent, constraintResult, anomalies, dataFlowImpact);
        RunLayer17CodeGraph(filePath, allStylePatterns, semanticEnrichment);

        var report = new UnifiedIntelligenceReport(
            filePath,
            scope,
            allStylePatterns,
            allSecurityFindings,
            semanticEnrichment,
            dataFlowImpact,
            causalCheck,
            anomalies,
            constraintResult,
            attentionResult,
            bayesianUpdates,
            thompsonResult,
            workingSnapshot,
            temporalCheck,
            metaResult,
            committeeResult,
            taskPlan,
            intentResult,
            cognitiveVerdict,
            cognitiveReasoningRes,
            predictiveCodingRes,
            contrastiveLossRes,
            now
        );

        RunPersistence(filePath, codeContent, contentHash, allStylePatterns, allSecurityFindings, semanticEnrichment, dataFlowImpact, committeeResult, intentResult, now, fileName, report);
        return report;
    }

    /// <summary>
    /// Attempts to retrieve a previously computed analysis result from SQLite cache.
    /// Returns a cached UnifiedIntelligenceReport if the file's content hash is unchanged,
    /// or null if the file is new/modified and requires full 12-layer analysis.
    /// 
    /// Query uses PRIMARY KEY (project_path, file_path) — always O(log n) via the implicit index.
    /// The additional content_hash check is a lightweight string comparison after index seek.
    /// </summary>
    private UnifiedIntelligenceReport? TryGetCachedReport(string filePath, string contentHash, string scope)
    {
        if (_database == null) return null;

        try
        {
            using var connection = _database.CreateConnection();
            connection.Open();
            using var cmd = connection.CreateCommand();

            // PRIMARY KEY lookup: (project_path, file_path) — B-tree seek, not a scan.
            // content_hash filter added in SQL to avoid deserializing stale rows.
            // analysis_version check invalidates stale caches after engine updates.
            cmd.CommandText = @"
                SELECT content_hash, risk_score, security_findings, style_patterns,
                       semantic_enrichment, analysis_version,
                       committee_verdict, committee_score, intent, analyzed_at,
                       full_report_json
                FROM   file_analysis_cache
                WHERE  project_path = @project_path
                  AND  file_path    = @file_path
                  AND  content_hash = @content_hash
                  AND  analysis_version = @analysis_version
                LIMIT  1;";

            int currentVersion = GetCacheVersion();
            cmd.Parameters.AddWithValue("@project_path",    _projectPath);
            cmd.Parameters.AddWithValue("@file_path",       filePath);
            cmd.Parameters.AddWithValue("@content_hash",    contentHash);
            cmd.Parameters.AddWithValue("@analysis_version", currentVersion);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;   // cache miss — hash changed, new file, or version mismatch

            string? fullReportJson = reader.IsDBNull(10) ? null : reader.GetString(10);
            if (!string.IsNullOrEmpty(fullReportJson))
            {
                try
                {
                    var cachedFull = JsonSerializer.Deserialize<UnifiedIntelligenceReport>(fullReportJson);
                    if (cachedFull != null)
                    {
                        return cachedFull with { FilePath = filePath, Scope = scope };
                    }
                }
                catch (Exception ex)
                {
                    EngineLogStream.Log($"[CACHE FULL DESERIALIZE FALLBACK] {ex.Message}");
                }
            }

            // Deserialize scalar fallback columns when full_report_json is absent
            double    riskScore        = reader.GetDouble(1);
            string    findingsJson     = reader.GetString(2);
            string    patternsJson     = reader.GetString(3);
            string?   semEnrichJson    = reader.IsDBNull(4) ? null : reader.GetString(4);
            int       storedVersion    = reader.GetInt32(5);
            string    verdict          = reader.GetString(6);
            double    committeeScore   = reader.GetDouble(7);
            string    intent           = reader.GetString(8);
            DateTime  analyzedAt       = DateTime.Parse(reader.GetString(9), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind);

            var secFindings = JsonSerializer.Deserialize<List<SecurityFindingDto>>(findingsJson) ?? new();
            var stylePatterns = JsonSerializer.Deserialize<List<string>>(patternsJson) ?? new();

            SemanticEnrichment? semanticEnrichment = null;
            if (!string.IsNullOrEmpty(semEnrichJson))
            {
                try { semanticEnrichment = JsonSerializer.Deserialize<SemanticEnrichment>(semEnrichJson); }
                catch { /* skip deserialization errors for backward compat */ }
            }

            // Reconstruct persisted fields including DataFlow, CommitteeDecision, and Intent
            var dataFlowImpact = new CausalChain(
                Array.Empty<string>(),
                Array.Empty<int>(),
                Array.Empty<string>(),
                riskScore);

            CommitteeDecisionResult? committeeDecision = !string.IsNullOrWhiteSpace(verdict)
                ? new CommitteeDecisionResult(
                    verdict.Equals("APPROVED", StringComparison.OrdinalIgnoreCase),
                    committeeScore,
                    Array.Empty<AgentVote>(),
                    $"Cached Committee Verdict: {verdict} (Score: {committeeScore:P0})")
                : null;

            IntentRecognitionResult? intentResult = Enum.TryParse<DeveloperIntentCategory>(intent, ignoreCase: true, out var parsedIntent)
                ? new IntentRecognitionResult(
                    parsedIntent,
                    0.75,
                    Array.Empty<string>(),
                    $"Cached Intent: {parsedIntent}")
                : null;

            return new UnifiedIntelligenceReport(
                FilePath:             filePath,
                Scope:                scope,
                DetectedStylePatterns: stylePatterns,
                SecurityFindings:     secFindings
                    .Select(f => new SecurityFinding(f.RuleId, f.Description, f.LineNumber, f.Severity))
                    .ToList(),
                SemanticEnrichment:   semanticEnrichment,
                DataFlowImpact:       dataFlowImpact,
                CausalReasoning:      null,
                Anomalies:            Array.Empty<AnomalyResult>(),
                ConstraintCheck:      new ConstraintVerificationResult(filePath, true, Array.Empty<ConstraintViolation>(), "Cached invariant status: verified on initial analysis"),
                AttentionContext:     null,
                BayesianUpdates:      Array.Empty<BayesianBeliefResult>(),
                ThompsonSampling:      null,
                WorkingMemorySnapshot: Array.Empty<WorkingContextItem>(),
                TemporalMemory:       null,
                MetaAdaptation:       null,
                CommitteeDecision:    committeeDecision,
                TaskPlan:             null,
                Intent:               intentResult,
                CognitiveVerdict:     null,
                CognitiveReasoning:   null,
                PredictiveCoding:     null,
                ContrastiveLoss:      null,
                ProcessedAt:          analyzedAt
            );
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"[CACHE LOOKUP ERROR] {ex.Message} — falling back to full analysis.");
            return null;
        }
    }

    /// <summary>
    /// Lightweight DTO for round-tripping security findings through the JSON cache column.
    /// Must stay in sync with the anonymous object serialized in the write path (UpsertFileAnalysisCacheOp).
    /// Severity is included to prevent silent data loss when cache results are returned
    /// instead of a fresh analysis (a cached Critical must not silently downgrade to High).
    /// </summary>
    private sealed record SecurityFindingDto(string RuleId, string Description, int LineNumber, string Severity);

    internal const int CurrentAnalysisVersion = 4;

    /// <summary>Returns canonical schema/pipeline cache version shared across reads and writes.</summary>
    internal static int GetCacheVersion() => CurrentAnalysisVersion;

    private static UnifiedIntelligenceReport EmptyReport(string filePath, string scope)
    {

        return new UnifiedIntelligenceReport(
            filePath, scope,
            Array.Empty<string>(), Array.Empty<SecurityFinding>(), null,
            null, null, Array.Empty<AnomalyResult>(), null, null,
            Array.Empty<BayesianBeliefResult>(), null, Array.Empty<WorkingContextItem>(),
            null, null, null, null, null,
            null,
            null, null, null,
            DateTime.UtcNow);
    }
}
