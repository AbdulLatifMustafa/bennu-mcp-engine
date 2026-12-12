using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Session;
using CodexEngine.Watcher;
using ModelContextProtocol.Server;

namespace CodexEngine.Mcp;

/// <summary>
/// Exposes MCP Tools for AI interaction with local statistical memory.
/// Design rationale: MCP server tools allow connected AI models to query preferences, predictions, and session briefings via JSON schemas.
/// </summary>
[McpServerToolType]
public class CodexMcpTools
{
    private readonly TendencyStore _tendencyStore;
    private readonly MarkovBehavior _markovBehavior;
    private readonly SnapshotManager _snapshotManager;
    private readonly CodexConfig _config;
    private readonly GitDiffInspector _gitDiffInspector;
    private readonly UnifiedIntelligencePipeline? _pipeline;
    private readonly CausalInferenceEngine? _causalEngine;
    private readonly EpisodicWorkingMemory? _episodicMemory;
    private readonly MultiAgentCommitteeReasoner? _committeeReasoner;
    private readonly TemporalPatternMiner? _temporalMiner;
    private readonly CascadeRefactoringSimulator? _cascadeSimulator;
    private readonly EngineeringCognitiveCore? _cognitiveCore;
    private readonly CodeGraphAnalyzer _codeGraph;

    private readonly DeepSemanticRealityAuditor _deepSemanticRealityAuditor;
    private readonly BackendSemanticRealityAuditor _backendSemanticRealityAuditor;
    private readonly UniversalLanguageRealityAuditor _universalLanguageRealityAuditor;
    private readonly McpResultVerificationEngine _mcpResultVerificationEngine;
    private readonly MultiFileSemanticEngine _multiFileSemanticEngine;
    private readonly CrossLanguageAnalyzer _crossLanguageAnalyzer;
    private readonly CodeMcpConnectionVerifier _codeMcpConnectionVerifier;

    private readonly TreeSitterLibraryRealityAuditor _treeSitterLibraryRealityAuditor;
    private readonly RuntimeCorrelationEngine _runtimeCorrelationEngine;
    private readonly IntelligentFixer _intelligentFixer;

    public CodexMcpTools(
        TendencyStore tendencyStore,
        MarkovBehavior markovBehavior,
        SnapshotManager snapshotManager,
        CodexConfig config,
        GitDiffInspector? gitDiffInspector = null,
        UnifiedIntelligencePipeline? pipeline = null,
        CausalInferenceEngine? causalEngine = null,
        EpisodicWorkingMemory? episodicMemory = null,
        MultiAgentCommitteeReasoner? committeeReasoner = null,
        TemporalPatternMiner? temporalMiner = null,
        CascadeRefactoringSimulator? cascadeSimulator = null,
        EngineeringCognitiveCore? cognitiveCore = null,
        CodeGraphAnalyzer? codeGraph = null,
        DeepSemanticRealityAuditor? deepSemanticRealityAuditor = null,
        BackendSemanticRealityAuditor? backendSemanticRealityAuditor = null,
        UniversalLanguageRealityAuditor? universalLanguageRealityAuditor = null,
        McpResultVerificationEngine? mcpResultVerificationEngine = null,
        MultiFileSemanticEngine? multiFileSemanticEngine = null,
        CrossLanguageAnalyzer? crossLanguageAnalyzer = null,
        CodeMcpConnectionVerifier? codeMcpConnectionVerifier = null,
        TreeSitterLibraryRealityAuditor? treeSitterLibraryRealityAuditor = null,
        RuntimeCorrelationEngine? runtimeCorrelationEngine = null,
        IntelligentFixer? intelligentFixer = null)
    {
        _tendencyStore = tendencyStore ?? throw new ArgumentNullException(nameof(tendencyStore));
        _markovBehavior = markovBehavior ?? throw new ArgumentNullException(nameof(markovBehavior));
        _snapshotManager = snapshotManager ?? throw new ArgumentNullException(nameof(snapshotManager));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _gitDiffInspector = gitDiffInspector ?? new GitDiffInspector(_tendencyStore, _config);
        _pipeline = pipeline;
        _causalEngine = causalEngine;
        _episodicMemory = episodicMemory;
        _committeeReasoner = committeeReasoner;
        _temporalMiner = temporalMiner;
        _cascadeSimulator = cascadeSimulator;
        _cognitiveCore = cognitiveCore;
        _codeGraph = codeGraph ?? new CodeGraphAnalyzer();

        _deepSemanticRealityAuditor = deepSemanticRealityAuditor ?? new DeepSemanticRealityAuditor();
        _backendSemanticRealityAuditor = backendSemanticRealityAuditor ?? new BackendSemanticRealityAuditor();
        _universalLanguageRealityAuditor = universalLanguageRealityAuditor ?? new UniversalLanguageRealityAuditor();
        _mcpResultVerificationEngine = mcpResultVerificationEngine ?? new McpResultVerificationEngine();
        _multiFileSemanticEngine = multiFileSemanticEngine ?? new MultiFileSemanticEngine();
        _crossLanguageAnalyzer = crossLanguageAnalyzer ?? new CrossLanguageAnalyzer();
        _codeMcpConnectionVerifier = codeMcpConnectionVerifier ?? new CodeMcpConnectionVerifier();

        _treeSitterLibraryRealityAuditor = treeSitterLibraryRealityAuditor ?? new TreeSitterLibraryRealityAuditor();
        _runtimeCorrelationEngine = runtimeCorrelationEngine ?? new RuntimeCorrelationEngine();
        _intelligentFixer = intelligentFixer ?? new IntelligentFixer(tendencyStore);
    }

    [McpServerTool(Name = "get_tendency_profile")]
    [Description("Gets developer tendency profile for a scope, strictly filtering statistical noise (Confidence < 20).")]
    public Dictionary<string, double> GetTendencyProfile(
        [Description("Developer scope identifier (defaults to active git scope)")] string? scope = null)
    {
        EngineLogStream.Log("[MCP TOOL CALL] AI Invoked 'get_tendency_profile' (Filtering Noise: Confidence >= 20)");
        string targetScope = scope ?? CodexConfig.ResolveDeveloperScope(_config.ProjectPath ?? Directory.GetCurrentDirectory(), _config);
        return _tendencyStore.GetTendencyProfile(targetScope);
    }

    [McpServerTool(Name = "get_project_briefing")]
    [Description("Retrieves a comprehensive briefing of the project, session snapshot, filtered tendencies, and struggles.")]
    public SessionSnapshot GetProjectBriefing()
    {
        EngineLogStream.Log("[MCP TOOL CALL] AI Invoked 'get_project_briefing' (Creating Session Snapshot)");
        return _snapshotManager.CreateSnapshot();
    }

    [McpServerTool(Name = "recall")]
    [Description("Recalls a specific statistical memory/tendency for a dimension.")]
    public string Recall(
        [Description("Dimension name to recall")] string dimension,
        [Description("Developer scope identifier")] string? scope = null)
    {
        string targetScope = scope ?? CodexConfig.ResolveDeveloperScope(_config.ProjectPath ?? Directory.GetCurrentDirectory(), _config);
        EngineLogStream.Log($"[MCP TOOL CALL] AI Invoked 'recall' (Querying Dimension: '{dimension}')");

        if (string.IsNullOrWhiteSpace(dimension))
        {
            throw new ArgumentException("Missing required parameter 'dimension'. Please specify a valid dimension name.", nameof(dimension));
        }

        var tendency = _tendencyStore.GetRawTendency(targetScope, dimension);

        if (tendency == null)
        {
            return $"No memory recorded yet for '{dimension}' under scope '{targetScope}'.";
        }

        if (tendency.Confidence < 20.0)
        {
            return $"Tentative memory for '{dimension}' under scope '{targetScope}': Probability = {tendency.Probability:F2}, Confidence = {tendency.Confidence:F1} (below Confidence >= 20 auto-apply threshold; use 'remember' with explicitDirective=true to confirm as an active rule).";
        }

        return $"Active rule '{dimension}' in scope '{targetScope}': Probability = {tendency.Probability:F2}, Confidence = {tendency.Confidence:F1}";
    }

    [McpServerTool(Name = "remember")]
    [Description("Records a developer preference or explicit directive into Bayesian statistical memory.")]
    public string Remember(
        [Description("Dimension name to remember (e.g. prefers_parameterized_sql, style_tabs_vs_spaces)")] string dimension,
        [Description("Whether the choice was accepted (true) or rejected (false)")] bool accepted = true,
        [Description("Developer scope identifier")] string? scope = null,
        [Description("True when the user/AI explicitly states a rule (immediately confirms Confidence >= 20); false for single passive observation")] bool explicitDirective = true)
    {
        string targetScope = scope ?? CodexConfig.ResolveDeveloperScope(_config.ProjectPath ?? Directory.GetCurrentDirectory(), _config);

        if (string.IsNullOrWhiteSpace(dimension))
        {
            return "Dimension parameter is required.";
        }

        var tendencyBefore = _tendencyStore.GetRawTendency(targetScope, dimension);
        double oldConfidence = tendencyBefore?.Confidence ?? 2.0;

        if (explicitDirective)
            _tendencyStore.ObserveExplicitDirective(targetScope, dimension, accepted);
        else
            _tendencyStore.Observe(targetScope, dimension, accepted);

        var tendencyAfter = _tendencyStore.GetRawTendency(targetScope, dimension);
        double newConfidence = tendencyAfter?.Confidence ?? 2.0;
        double newProb = tendencyAfter?.Probability ?? (accepted ? 1.0 : 0.0);

        bool passedThreshold = oldConfidence < 20.0 && newConfidence >= 20.0;
        int obsCount = (int)Math.Max(1.0, newConfidence - 2.0);

        if (obsCount == 1 || obsCount % 10 == 0 || passedThreshold || explicitDirective)
        {
            string thresholdBonus = passedThreshold ? " -> THRESHOLD PASSED (Pattern Confirmed!)" : "";
            EngineLogStream.Log($"[MCP AI TOOL Remember] AI Invoked 'remember' (Recording Preference: '{dimension}' => {(accepted ? "ACCEPTED" : "REJECTED")} | Conf: {newConfidence:F1}{thresholdBonus})");
        }

        string status = newConfidence >= 20.0
            ? "CONFIRMED as active developer rule"
            : "stored as tentative observation (< 20 confidence threshold)";
        return $"Recorded '{dimension}' ({(accepted ? "accepted" : "rejected")}) under scope '{targetScope}' — Probability={newProb:F2}, Confidence={newConfidence:F1} ({status}).";
    }

    [McpServerTool(Name = "predict_next_file")]
    [Description("Predicts the next file the developer is likely to visit based on Markov transitions.")]
    public string PredictNextFile(
        [Description("Current file path or file name")] string currentFile,
        [Description("Minimum required probability confidence (0.0 to 1.0)")] double minConfidence = 0.4)
    {
        EngineLogStream.Log($"[AI Markov Predictor] AI requesting next file prediction from '{Path.GetFileName(currentFile)}'");

        if (string.IsNullOrWhiteSpace(currentFile))
        {
            return "Current file parameter is required.";
        }

        string? prediction = _markovBehavior.PredictNext(currentFile, minConfidence);
        if (prediction == null)
        {
            return $"No next file prediction met the minimum confidence threshold ({minConfidence:P0}).";
        }

        EngineLogStream.Log($"[AI Markov Prediction] Next likely target file => '{Path.GetFileName(prediction)}'");
        return $"Predicted next file: {prediction}";
    }

    [McpServerTool(Name = "inspect_git_changes")]
    [Description("Inspects staged Git diffs against high-confidence developer tendencies, returning recommendations, preview diffs, and optional auto-fix with build rollback safety.")]
    public GitInspectionResult InspectGitChanges(
        [Description("Target git repository path (defaults to active project path)")] string? path = null,
        [Description("Minimum confidence threshold for baseline tendencies (default 0.7)")] double minConfidence = 0.7,
        [Description("Whether to automatically apply proposed fixes with build verification and instant rollback (default false)")] bool applyFix = false)
    {
        EngineLogStream.Log($"[AI Code Audit] AI inspecting staged Git diffs (Auto-Fix: {applyFix}, MinConfidence: {minConfidence:P0})");
        string targetPath = path ?? _config.ProjectPath ?? Directory.GetCurrentDirectory();
        var result = _gitDiffInspector.InspectStagedChanges(targetPath, minConfidence, applyFix);
        if (result.Recommendations != null && result.Recommendations.Count > 0)
        {
            foreach (var rec in result.Recommendations)
            {
                EngineLogStream.Log($"  ├─ Proposal for '{Path.GetFileName(rec.FilePath)}': {rec.Message}");
            }
        }
        return result;
    }

    [McpServerTool(Name = "reason_over_code_changes")]
    [Description("Evaluates candidate code transformations using cognitive heuristic metrics (feature scoring, softmax, and entropy) to select preferred architectural patterns.")]
    public CognitiveReasoningResult ReasonOverCodeChanges(
        [Description("File path or context identifier")] string filePath,
        [Description("Original or current code snippet")] string codeContent,
        [Description("Candidate transformed code options")] string[] candidateCodes)
    {
        EngineLogStream.Log($"[AI Solution Evaluation] AI evaluating {candidateCodes?.Length ?? 0} candidate code solution(s) for '{Path.GetFileName(filePath)}'");
        string targetScope = CodexConfig.ResolveDeveloperScope(_config.ProjectPath ?? Directory.GetCurrentDirectory(), _config);
        var devProfile = _tendencyStore.GetTendencyProfile(targetScope);

        var engine = new CognitiveReasoningEngine();
        var hypotheses = new List<(string Id, string Description, string Code, IReadOnlyList<string> Features)>();

        if (candidateCodes != null)
        {
            for (int i = 0; i < candidateCodes.Length; i++)
            {
                string code = candidateCodes[i];
                string id = $"Candidate_{i + 1}";
                var features = ExtractCandidateFeatures(filePath, code);
                string desc = DescribeCandidate(filePath, code, features);
                hypotheses.Add((id, desc, code, features));
            }
        }

        if (hypotheses.Count == 0)
        {
            hypotheses.Add(("Original", "Unchanged original code", codeContent, new[] { "baseline" }));
        }

        var result = engine.ReasonOverHypotheses(filePath, hypotheses, devProfile);
        EngineLogStream.Log($"[AI Solution Recommended] Selected: {result.SelectedHypothesisId} | Confidence: {result.BestProbability:P0} | Uncertainty Entropy: {result.EntropyUncertainty:F3}");
        return result;
    }

    private static List<string> ExtractCandidateFeatures(string filePath, string code)
    {
        var features = new List<string>();
        if (code.Contains("record ")) features.Add("prefers_record_types");
        if (code.Contains("async ") || code.Contains("await ")) features.Add("prefers_async_await");
        if (code.Contains("f\"") || code.Contains("f'")) features.Add("prefers_fstrings");
        if (code.Contains("const ")) features.Add("convert_to_const");
        if (code.Contains("guard let")) features.Add("prefers_guard_let");
        if (code.Contains("def ") && code.Contains(": ") && code.Contains("->")) features.Add("type_hints");
        if ((code.Contains("execute(") || code.Contains("SqlParameter")) &&
            (code.Contains(", (") || code.Contains("?") || code.Contains("%s,") || code.Contains("Parameters.Add")))
            features.Add("prefers_parameterized_sql");
        string candLang = MultiAgentCommitteeReasoner.DetectLanguage(code, filePath);
        var secAnalyzer = ExpertSecurityAnalyzerRegistry.Resolve(candLang, filePath);
        bool cleanSec = secAnalyzer == null || secAnalyzer.Analyze(filePath, code).Count == 0;
        if (cleanSec && !System.Text.RegularExpressions.Regex.IsMatch(code, @"(?i)(select\s+.+\s+from).+['""]\s*\+"))
            features.Add("sanitized_input");
        return features.Distinct().ToList();
    }

    private static string DescribeCandidate(string filePath, string code, IReadOnlyList<string> features)
    {
        string lang = MultiAgentCommitteeReasoner.DetectLanguage(code, filePath);
        if (code.Contains("record ")) return $"Record type declaration ({lang})";
        if (features.Contains("prefers_parameterized_sql")) return $"Parameterized SQL implementation ({lang})";
        if (features.Contains("prefers_fstrings")) return $"F-string formatted implementation ({lang})";
        if (features.Contains("prefers_async_await")) return $"Async implementation ({lang})";
        return $"Candidate implementation ({lang})";
    }

    private string EnsureWithinProjectRoot(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path must not be empty.", nameof(filePath));

        string projectRoot = Path.GetFullPath(_config.ProjectPath ?? Directory.GetCurrentDirectory())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string fullPath = Path.IsPathRooted(filePath)
            ? Path.GetFullPath(filePath)
            : Path.GetFullPath(Path.Combine(projectRoot, filePath));
        string rootWithSep = projectRoot + Path.DirectorySeparatorChar;

        if (!fullPath.Equals(projectRoot, StringComparison.OrdinalIgnoreCase) &&
            !fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Path traversal detected: '{filePath}' resolves outside the project root '{projectRoot}'.");
        }

        return fullPath;
    }

    [McpServerTool(Name = "analyze_file_deep")]
    [Description("Executes Unified Intelligence Pipeline over a file, evaluating AST, DataFlow, Anomalies, Constraints, Bayesian belief heuristics, and Intent.")]
    public UnifiedIntelligenceReport AnalyzeFileDeep(
        [Description("Absolute or relative file path to analyze")] string filePath,
        [Description("Code content to analyze (optional if file exists on disk)")] string? codeContent = null,
        [Description("Response granularity: 'compact' (concise token-saving summary), 'standard' (default 12-layer structured report), or 'full' (exhaustive raw diagnostic payload)")] string detailLevel = "standard")
    {
        EngineLogStream.Log($"[AI Deep Analysis] AI triggering 12-Layer Intelligence Pipeline (Level: '{detailLevel}') for '{Path.GetFileName(filePath)}'");
        string scope = CodexConfig.ResolveDeveloperScope(_config.ProjectPath ?? Directory.GetCurrentDirectory(), _config);
        string fullPath = EnsureWithinProjectRoot(filePath);

        string content = codeContent ?? (File.Exists(fullPath) ? File.ReadAllText(fullPath) : string.Empty);
        if (string.IsNullOrEmpty(content) && !File.Exists(fullPath))
        {
            throw new ArgumentException($"File not found: '{filePath}' does not exist and no codeContent was provided.");
        }

        if (_pipeline != null)
        {
            var report = _pipeline.ProcessFile(fullPath, content, scope);

            // Layer 14: Record runtime observation for reality correlation
            if (_cognitiveCore != null)
            {
                _cognitiveCore.ObservationStore.Record(new CodexEngine.Parser.RuntimeObservation(
                    filePath: fullPath,
                    calleeName: "ProcessFile",
                    wasInvoked: true,
                    returnedSuccess: report != null,
                    observationSource: "MCP_TOOL"));

                // Also record observations for each style pattern detected (call-level evidence)
                if (report != null)
                {
                    foreach (var pattern in report.DetectedStylePatterns)
                    {
                        _cognitiveCore.ObservationStore.Record(new CodexEngine.Parser.RuntimeObservation(
                            filePath: fullPath,
                            calleeName: pattern,
                            wasInvoked: true,
                            returnedSuccess: true,
                            observationSource: "MCP_TOOL"));
                    }

                    // Correlate only verdicts associated with the analyzed file
                    var verdicts = _cognitiveCore.KnowledgeGraph.GetVerdictsForFile(fullPath);
                    foreach (var verdict in verdicts)
                    {
                        _cognitiveCore.CorrelateWithRuntime(fullPath, verdict);
                    }
                }
            }

            RecordMcpNavigation(fullPath, report, content);

            return ProjectReportByDetailLevel(report!, detailLevel);
        }

        return new UnifiedIntelligenceReport(
            fullPath, scope,
            Array.Empty<string>(), Array.Empty<SecurityFinding>(), null,
            null, null, Array.Empty<AnomalyResult>(), null, null,
            Array.Empty<BayesianBeliefResult>(), null, Array.Empty<WorkingContextItem>(),
            null, null, null, null, null,
            null,
            null, null, null,
            DateTime.UtcNow);
    }

    private static UnifiedIntelligenceReport ProjectReportByDetailLevel(UnifiedIntelligenceReport report, string detailLevel)
    {
        if (report == null) throw new ArgumentNullException(nameof(report));

        if (string.Equals(detailLevel, "compact", StringComparison.OrdinalIgnoreCase))
        {
            return new UnifiedIntelligenceReport(
                FilePath: report.FilePath,
                Scope: report.Scope,
                DetectedStylePatterns: report.DetectedStylePatterns,
                SecurityFindings: report.SecurityFindings.Take(3).ToList(),
                SemanticEnrichment: report.SemanticEnrichment != null ? new SemanticEnrichment(
                    Declarations: Array.Empty<SemanticDeclaration>(),
                    References: Array.Empty<SemanticReference>(),
                    CallEdges: Array.Empty<SemanticCallEdge>(),
                    Scopes: Array.Empty<SemanticScope>(),
                    TotalNamedSymbols: report.SemanticEnrichment.TotalNamedSymbols,
                    MaxScopeDepth: report.SemanticEnrichment.MaxScopeDepth,
                    ConfidenceScore: report.SemanticEnrichment.ConfidenceScore
                ) : null,
                DataFlowImpact: report.DataFlowImpact != null
                    ? new CausalChain(Array.Empty<string>(), Array.Empty<int>(), report.DataFlowImpact.AffectedFunctions.Take(3).ToList(), report.DataFlowImpact.RiskScore)
                    : null,
                CausalReasoning: null,
                Anomalies: Array.Empty<AnomalyResult>(),
                ConstraintCheck: report.ConstraintCheck,
                AttentionContext: null,
                BayesianUpdates: Array.Empty<BayesianBeliefResult>(),
                ThompsonSampling: null,
                WorkingMemorySnapshot: Array.Empty<WorkingContextItem>(),
                TemporalMemory: null,
                MetaAdaptation: null,
                CommitteeDecision: report.CommitteeDecision != null
                    ? report.CommitteeDecision with { AgentVotes = Array.Empty<AgentVote>() }
                    : null,
                TaskPlan: null,
                Intent: report.Intent != null
                    ? report.Intent with { SupportingEvidence = Array.Empty<string>() }
                    : null,
                CognitiveVerdict: null,
                CognitiveReasoning: null,
                PredictiveCoding: null,
                ContrastiveLoss: null,
                ProcessedAt: report.ProcessedAt
            );
        }

        if (string.Equals(detailLevel, "standard", StringComparison.OrdinalIgnoreCase))
        {
            return report with
            {
                SecurityFindings = report.SecurityFindings.Take(10).ToList(),
                SemanticEnrichment = report.SemanticEnrichment != null ? new SemanticEnrichment(
                    Declarations: report.SemanticEnrichment.Declarations.Take(15).ToList(),
                    References: report.SemanticEnrichment.References.Take(15).ToList(),
                    CallEdges: report.SemanticEnrichment.CallEdges.Take(15).ToList(),
                    Scopes: report.SemanticEnrichment.Scopes.Take(10).ToList(),
                    TotalNamedSymbols: report.SemanticEnrichment.TotalNamedSymbols,
                    MaxScopeDepth: report.SemanticEnrichment.MaxScopeDepth,
                    ConfidenceScore: report.SemanticEnrichment.ConfidenceScore
                ) : null,
                DataFlowImpact = report.DataFlowImpact != null
                    ? new CausalChain(
                        report.DataFlowImpact.AffectedVars.Take(15).ToList(),
                        report.DataFlowImpact.AffectedLines.Take(15).ToList(),
                        report.DataFlowImpact.AffectedFunctions.Take(10).ToList(),
                        report.DataFlowImpact.RiskScore)
                    : null,
                Anomalies = report.Anomalies.Take(10).ToList(),
                BayesianUpdates = report.BayesianUpdates.Take(10).ToList(),
                WorkingMemorySnapshot = report.WorkingMemorySnapshot.Take(5).ToList(),
                TemporalMemory = null,
                MetaAdaptation = null,
                CognitiveReasoning = null,
                PredictiveCoding = null,
                ContrastiveLoss = null
            };
        }

        return report;
    }

    private void RecordMcpNavigation(string fullPath, UnifiedIntelligenceReport? report, string? content = null)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return;

        _markovBehavior.RecordVisit(fullPath);

        if (_episodicMemory != null && report != null)
        {
            var syms = report.DetectedStylePatterns
                .Concat(report.SecurityFindings.Select(f => f.RuleId))
                .Distinct()
                .ToList();
            string hash = ShortHasher.ComputeShortHash(content ?? fullPath);
            _episodicMemory.PushWorkingContext(fullPath, hash, syms);
        }
    }

    [McpServerTool(Name = "get_causal_effects")]
    [Description("Evaluates observational frequency counts and heuristic Do-Calculus P(Effect | do(Cause)) to evaluate causal relationships.")]
    public CausalEffectResult GetCausalEffects(
        [Description("Cause action name (e.g. UseHttpClient)")] string cause,
        [Description("Effect outcome name (e.g. AddAsyncAwait)")] string effect)
    {
        EngineLogStream.Log($"[AI Causal Analysis] AI evaluating Pearl Do-Calculus P({effect} | do({cause}))");
        var engine = _causalEngine ?? new CausalInferenceEngine();
        return engine.EvaluateCausalEffect(cause, effect);
    }

    [McpServerTool(Name = "get_episodic_memory")]
    [Description("Recalls long-term episodic coding sessions and working memory history matching a file or scope.")]
    public IReadOnlyList<EpisodicMemoryEntry> GetEpisodicMemory(
        [Description("File path or scope filter")] string query)
    {
        EngineLogStream.Log($"[AI Episodic Memory] AI querying long-term session history matching '{query}'");
        var memory = _episodicMemory ?? new EpisodicWorkingMemory();
        return memory.RecallEpisodicEntries(query);
    }

    [McpServerTool(Name = "committee_vote")]
    [Description("Runs Multi-Agent Committee weighted voting across Security, Performance, and Readability virtual expert agents over proposed code.")]
    public CommitteeDecisionResult CommitteeVote(
        [Description("Proposal identifier")] string proposalId,
        [Description("Candidate code content to review")] string codeContent,
        [Description("Optional file path hint (e.g. auth_service.py) for accurate language detection and security rule dispatch")] string? filePath = null)
    {
        EngineLogStream.Log($"[AI Committee Audit] Multi-Agent Expert Committee reviewing proposal '{proposalId}'...");
        var committee = _committeeReasoner ?? new MultiAgentCommitteeReasoner();
        var result = committee.EvaluateProposal(proposalId, codeContent, filePath);
        
        foreach (var vote in result.AgentVotes)
        {
            EngineLogStream.Log($"  ├─ [{vote.AgentName}] Score: {vote.Score:P0} | Verdict: {(vote.ApproveProposal ? "APPROVED" : "REJECTED")} | {vote.Rationale}");
        }
        EngineLogStream.Log($"[AI Committee Verdict] Proposal '{proposalId}' => {(result.FinalApproved ? "APPROVED" : "REJECTED")} (Weighted Score: {result.WeightedApprovalScore:P0})");
        return result;
    }

    [McpServerTool(Name = "mine_workflow_patterns")]
    [Description("Mines GSP sequential workflow patterns over developer session file edit sequences.")]
    public TemporalMiningResult MineWorkflowPatterns(
        [Description("Minimum support frequency threshold (default 1)")] int minSupport = 1)
    {
        EngineLogStream.Log($"[AI Workflow Miner] Mining GSP Sequential Workflow Patterns (MinSupport: {minSupport})");
        var miner = _temporalMiner ?? new TemporalPatternMiner();
        return miner.MinePatterns(minSupport);
    }

    [McpServerTool(Name = "simulate_refactoring_cascade")]
    [Description("Simulates refactoring impact downstream across dependent files, predicting compilation breaks and ripple risk score.")]
    public CascadeSimulationResult SimulateRefactoringCascade(
        [Description("Target file path to refactor")] string targetFile,
        [Description("Original code content")] string originalCode,
        [Description("Proposed refactored code content")] string proposedCode,
        [Description("Optional list of dependent file paths to check")] string[]? dependentFiles = null)
    {
        EngineLogStream.Log($"[AI Refactoring Verification] Simulating downstream build impact for '{Path.GetFileName(targetFile)}'...");
        var simulator = _cascadeSimulator ?? new CascadeRefactoringSimulator();
        IReadOnlyList<string>? deps = dependentFiles;
        var result = simulator.SimulateRefactoring(targetFile, originalCode, proposedCode, deps);
        EngineLogStream.Log($"[AI Refactoring Result] Dry-run Build: {(result.DryRunBuildPassed ? "PASSED" : "FAILED")} | Broken References: {result.TotalBrokenReferences}");
        return result;
    }

    [McpServerTool(Name = "get_gcn_importance")]
    [Description("Retrieves top ranked files/symbols in the project according to degree centrality structural importance analysis.")]
    public List<CodeGraphNode> GetGcnImportance(
        [Description("Maximum number of bottleneck nodes to return (default 10)")] int limit = 10)
    {
        EngineLogStream.Log($"[AI Graph Analysis] Retrieving GCN code structural importance (Limit: {limit})");
        var graphResult = _codeGraph.AnalyzeGraph();
        
        // Sort nodes by their GCN importance scores descending
        var sortedNodes = graphResult.Nodes
            .OrderByDescending(n => graphResult.ImportanceScores.TryGetValue(n.NodeId, out double score) ? score : 0.0)
            .Take(limit)
            .ToList();

        return sortedNodes;
    }

    [McpServerTool(Name = "run_deep_semantic_audit")]
    [Description("Runs the multi-language deep semantic reality audit verifying reference, type, call, DFG, and taint engines.")]
    public IReadOnlyList<DeepSemanticRealityAuditor.LanguageDeepAuditResult> RunDeepSemanticAudit()
    {
        EngineLogStream.Log("[MCP TOOL CALL] Running Deep Semantic Reality Audit...");
        return _deepSemanticRealityAuditor.RunDeepAudit();
    }

    [McpServerTool(Name = "run_backend_reality_audit")]
    [Description("Runs the backend semantic reality audit returning capability proofs across compiler and lexical backends.")]
    public IReadOnlyList<LanguageBackendAuditProof> RunBackendRealityAudit()
    {
        EngineLogStream.Log("[MCP TOOL CALL] Running Backend Semantic Reality Audit...");
        return _backendSemanticRealityAuditor.RunAudit();
    }

    [McpServerTool(Name = "run_language_reality_audit")]
    [Description("Runs the universal language reality audit inspecting parser, CFG, and analyzer metrics per language.")]
    public IReadOnlyList<AuditLanguageResult> RunLanguageRealityAudit()
    {
        EngineLogStream.Log("[MCP TOOL CALL] Running Language Reality Audit...");
        return _universalLanguageRealityAuditor.RunAudit();
    }

    [McpServerTool(Name = "verify_mcp_result")]
    [Description("Verifies an MCP tool execution output against its schema and postcondition contract.")]
    public string VerifyMcpResult(
        [Description("Tool name target")] string toolName,
        [Description("Raw execution output payload")] string rawOutput,
        [Description("Input arguments string")] string inputArguments)
    {
        EngineLogStream.Log($"[MCP TOOL CALL] Verifying MCP execution results for '{toolName}'...");
        var contract = new McpCapabilityContract(
            ServerName: "unknown",
            ToolName: toolName,
            Inputs: Array.Empty<McpInputContract>(),
            Output: new McpOutputContract("string", "text"),
            Preconditions: Array.Empty<string>(),
            Postconditions: Array.Empty<string>()
        );
        var status = _mcpResultVerificationEngine.VerifyResult(contract, inputArguments, rawOutput, out var err);
        return $"Verification Status: {status} | Error: {err ?? "None"}";
    }

    [McpServerTool(Name = "analyze_multi_file_semantics")]
    [Description("Analyzes cross-file imports, references, and symbol dependencies across multiple source files.")]
    public MultiFileSemanticEngine.MultiFileAnalysisResult AnalyzeMultiFileSemantics(
        [Description("Language ID")] string languageId,
        [Description("List of file paths")] List<string> filePaths,
        [Description("List of corresponding code content strings")] List<string> fileContents)
    {
        EngineLogStream.Log($"[MCP TOOL CALL] Analyzing multi-file semantics for {filePaths.Count} files...");
        var files = new List<(string FilePath, string Code)>();
        for (int i = 0; i < Math.Min(filePaths.Count, fileContents.Count); i++)
        {
            files.Add((filePaths[i], fileContents[i]));
        }
        return _multiFileSemanticEngine.Analyze(new MultiFileSemanticEngine.MultiFileInput(languageId, files));
    }

    [McpServerTool(Name = "trace_cross_language_boundary")]
    [Description("Traces cross-language call and contract linkages between serialized frontend and backend semantic models.")]
    public IReadOnlyList<CrossLanguageLink> TraceCrossLanguageBoundary(
        [Description("JSON serialized UniversalSemanticModel for frontend")] string frontendModelJson,
        [Description("JSON serialized UniversalSemanticModel for backend")] string backendModelJson)
    {
        EngineLogStream.Log("[MCP TOOL CALL] Tracing cross-language boundary linkages...");
        try
        {
            return _crossLanguageAnalyzer.TraceContractJson(frontendModelJson, backendModelJson);
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Trace boundaries deserialization error: {ex.Message}");
        }
        return Array.Empty<CrossLanguageLink>();
    }

    [McpServerTool(Name = "verify_code_mcp_connection")]
    [Description("Verifies static code-to-runtime MCP execution chains across serialized evidence graphs.")]
    public string VerifyCodeMcpConnection(
        [Description("JSON serialized EvidenceGraph for code")] string codeGraphJson,
        [Description("JSON serialized EvidenceGraph for execution")] string executionGraphJson,
        [Description("Method symbol identifier starting the chain")] string startMethodId,
        [Description("Target downstream MCP tool name")] string targetToolName)
    {
        EngineLogStream.Log($"[MCP TOOL CALL] Verifying code-to-MCP call chain starting at '{startMethodId}'...");
        try
        {
            var codeGraph = JsonSerializer.Deserialize<EvidenceGraph>(codeGraphJson);
            var execGraph = JsonSerializer.Deserialize<EvidenceGraph>(executionGraphJson);
            if (codeGraph != null && execGraph != null)
            {
                bool success = _codeMcpConnectionVerifier.VerifyChain(codeGraph, execGraph, startMethodId, targetToolName, out var nodes);
                return $"Call Chain Verified: {success} | Nodes in Chain: {string.Join(" -> ", nodes)}";
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Verify chain deserialization error: {ex.Message}");
        }
        return "Verification Failed: Deserialization Exception";
    }

    [McpServerTool(Name = "run_treesitter_library_reality_audit")]
    [Description("Audits registered Tree-sitter grammars against loaded native libraries and AST parsing capability on disk.")]
    public TreeSitterLibraryRealityAuditor.TreeSitterLibraryAuditReport RunTreeSitterLibraryRealityAudit()
    {
        EngineLogStream.Log("[MCP TOOL CALL] Auditing Tree-sitter library installations...");
        return _treeSitterLibraryRealityAuditor.RunFullAudit();
    }

    [McpServerTool(Name = "correlate_runtime_execution")]
    [Description("Correlates static code analysis connections against observed runtime MCP executions.")]
    public string CorrelateRuntimeExecution(
        [Description("Whether static connection was found")] bool hasStaticConnection,
        [Description("Whether runtime execution was observed")] bool hasRuntimeExecution,
        [Description("Static tool name")] string staticToolName,
        [Description("Runtime tool name")] string runtimeToolName)
    {
        EngineLogStream.Log($"[MCP TOOL CALL] Correlating static and runtime evidence for '{staticToolName}' vs '{runtimeToolName}'...");
        var status = _runtimeCorrelationEngine.Correlate(hasStaticConnection, hasRuntimeExecution, staticToolName, runtimeToolName);
        return $"Correlation Verdict: {status}";
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  AI Collaboration Tools
    // ══════════════════════════════════════════════════════════════════════════

    [McpServerTool(Name = "apply_fix")]
    [Description("Proposes or applies an intelligent AST-aware fix using IntelligentFixer (defaults to dry-run preview). Supports C#, JS/TS, Python, Swift.")]
    public string ApplyFix(
        [Description("Absolute or project-relative file path to modify")] string filePath,
        [Description("Tendency (prefers_record_types, convert_var_to_let, convert_to_const, prefers_fstrings, prefers_guard_let)")] string tendency,
        [Description("Developer scope for tendency lookup")] string devScope = "default",
        [Description("Whether to write modifications to disk (defaults to false for safe dry-run preview)")] bool writeToDisk = false)
    {
        string fullPath = EnsureWithinProjectRoot(filePath);
        if (!File.Exists(fullPath))
            throw new ArgumentException($"File not found: {filePath}");

        string content = File.ReadAllText(fullPath);
        var proposal = _intelligentFixer.ProposeFix(fullPath, content, tendency, devScope);

        if (!proposal.BuildPassed)
        {
            return $"⚠️ Fix proposed but build check flagged warnings.\n{proposal.Rationale}\n\nDiff:\n{proposal.Diff}";
        }

        if (writeToDisk)
        {
            string updated = proposal.McpContext is FixProposalContext ctx
                ? ctx.ProposedCode
                : ((dynamic)proposal.McpContext).proposedCode;
            File.WriteAllText(fullPath, updated);
            return $"✅ Fix applied to disk.\n{proposal.Rationale}\n\nDiff:\n{proposal.Diff}";
        }

        return $"🔍 Dry-Run Preview (file unchanged):\n{proposal.Rationale}\n\nDiff:\n{proposal.Diff}\n\n(Pass writeToDisk: true to apply to file)";
    }

    private readonly HyperDimensionalCognitiveCompressor _hyperCompressor = new();

    [McpServerTool(Name = "quantum_hyper_compress")]
    [Description("Executes 64-bit hyper-dimensional topological vector compression, Von Neumann spectral graph entropy calculation, and Poincaré disk embedding mapping.")]
    public string QuantumHyperCompress(
        [Description("Optional comma-separated list of symbols to compress")] string? symbols = null,
        [Description("Optional code content snippet to compress")] string? codeContent = null)
    {
        try
        {
            EngineLogStream.Log("[AI Hyper-Compressor] Running 64-bit hyper-dimensional vector compression & spectral graph entropy analysis...");
            var symList = (symbols ?? "").Split(new[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var res = _hyperCompressor.CompressCodebaseState(symList, codeContent ?? "");
            return JsonSerializer.Serialize(res, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"HyperCompress error: {ex.Message}");
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool(Name = "fixer_capabilities")]
    [Description("Lists all fix tendencies and which languages they support.")]
    public string FixerCapabilities()
    {
        return _intelligentFixer.DescribeCapabilities();
    }

    [McpServerTool(Name = "health_check")]
    [Description("Verifies core engines and registered sub-services are initialized and responsive.")]
    public string HealthCheck()
    {
        var checks = new System.Text.StringBuilder();
        checks.AppendLine("=== Bennu Health Check ===");
        checks.AppendLine($"Pipeline: {(_pipeline != null ? "OK" : "MISSING")}");
        checks.AppendLine($"TendencyStore: {(_tendencyStore != null ? "OK" : "MISSING")}");
        checks.AppendLine($"MarkovBehavior: {(_markovBehavior != null ? "OK" : "MISSING")}");
        checks.AppendLine($"IntelligentFixer: {(_intelligentFixer != null ? "OK" : "MISSING")}");
        checks.AppendLine($"CausalInferenceEngine: {(_causalEngine != null ? "OK" : "INITIALIZED (Lazy)")}");
        checks.AppendLine($"EpisodicWorkingMemory: {(_episodicMemory != null ? "OK" : "INITIALIZED (Lazy)")}");
        checks.AppendLine($"MultiAgentCommitteeReasoner: {(_committeeReasoner != null ? "OK" : "INITIALIZED (Lazy)")}");
        checks.AppendLine($"TemporalPatternMiner: {(_temporalMiner != null ? "OK" : "INITIALIZED (Lazy)")}");
        checks.AppendLine($"CascadeRefactoringSimulator: {(_cascadeSimulator != null ? "OK" : "INITIALIZED (Lazy)")}");
        checks.AppendLine($"EngineeringCognitiveCore: {(_cognitiveCore != null ? "OK" : "INITIALIZED (Lazy)")}");
        checks.AppendLine($"CodeGraphAnalyzer: {(_codeGraph != null ? "OK" : "MISSING")}");
        checks.AppendLine();
        checks.AppendLine($"Total symbols: {ProjectSymbolIndex.Count}");
        checks.AppendLine($"Grammars: {Parser.TreeSitterGrammarRegistry.Instance.GetAllRegisteredGrammars().Count}");
        return checks.ToString();
    }

    [McpServerTool(Name = "reindex_symbols")]
    [Description("Clears and rescans workspace files to rebuild the project symbol index.")]
    public string ReindexSymbols(
        [Description("Optional project directory path (defaults to current directory)")] string? projectPath = null)
    {
        EngineLogStream.Log("[MCP TOOL CALL] Reindexing project symbols...");
        ProjectSymbolIndex.Clear();
        string targetPath = !string.IsNullOrWhiteSpace(projectPath) && Directory.Exists(projectPath) 
            ? projectPath 
            : (_config.ProjectPath ?? Directory.GetCurrentDirectory());
        int scannedFiles = 0;

        if (Directory.Exists(targetPath))
        {
            var validExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".cs", ".py", ".ts", ".js", ".rs", ".go", ".java", ".cpp", ".h", ".c" };
            List<string> allFiles = new();
            try
            {
                allFiles = Directory.EnumerateFiles(targetPath, "*.*", SearchOption.AllDirectories)
                    .Where(f =>
                    {
                        string norm = f.Replace('/', '\\').ToLowerInvariant();
                        return !norm.Contains("\\bin\\") && !norm.Contains("\\obj\\") && !norm.Contains("\\.git\\") && !norm.Contains("\\node_modules\\") && validExts.Contains(Path.GetExtension(f));
                    })
                    .ToList();
            }
            catch { }

            var deadline = DateTime.UtcNow.AddMilliseconds(2000);
            var remainingFiles = new List<string>();
            var syncPolyglot = new TreeSitterPolyglotAnalyzer();

            foreach (var file in allFiles)
            {
                if (DateTime.UtcNow > deadline)
                {
                    remainingFiles.Add(file);
                    continue;
                }
                try
                {
                    string content = File.ReadAllText(file);
                    string langId = TreeSitterPolyglotAnalyzer.DetectLanguage(file);
                    var res = syncPolyglot.Analyze(file, content);
                    if (res.SemanticEnrichment != null)
                    {
                        ProjectSymbolIndex.Ingest(res.SemanticEnrichment, file, langId);
                    }
                    scannedFiles++;
                }
                catch { }
            }

            // Launch non-blocking background indexing task for remaining files in large projects
            if (remainingFiles.Count > 0)
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    var bgPolyglot = new TreeSitterPolyglotAnalyzer();
                    foreach (var file in remainingFiles)
                    {
                        try
                        {
                            string content = File.ReadAllText(file);
                            string langId = TreeSitterPolyglotAnalyzer.DetectLanguage(file);
                            var res = bgPolyglot.Analyze(file, content);
                            if (res.SemanticEnrichment != null)
                            {
                                ProjectSymbolIndex.Ingest(res.SemanticEnrichment, file, langId);
                            }
                        }
                        catch { }
                    }
                    EngineLogStream.Log($"[BACKGROUND INDEXER] Finished indexing {remainingFiles.Count} remaining project files in background.");
                });
            }
        }

        return $"✅ Project symbol index refreshed. Scanned {scannedFiles} file(s) synchronously. Total symbols: {ProjectSymbolIndex.Count}.";
    }

    [McpServerTool(Name = "vacuum_database")]
    [Description("Executes SQLite VACUUM maintenance to compress database files and reclaim unused disk space.")]
    public string VacuumDatabase()
    {
        EngineLogStream.Log("[MCP TOOL CALL] Executing SQLite database maintenance (VACUUM)...");
        var db = new CodexEngine.Persistence.Database(new CodexConfig());
        db.VacuumDatabase();
        return "✅ SQLite database maintenance (VACUUM & PRAGMA optimize) completed successfully.";
    }

    [McpServerTool(Name = "set_log_level")]
    [Description("Sets the minimum log level at runtime. Levels: Debug, Info, Warn, Error.")]
    public string SetLogLevel(
        [Description("Log level: Debug, Info, Warn, or Error")] string level)
    {
        if (Enum.TryParse<EngineLogStream.LogLevel>(level, true, out var parsed))
        {
            EngineLogStream.MinLevel = parsed;
            return $"Log level set to {parsed}.";
        }
        return $"Invalid level '{level}'. Valid: Debug, Info, Warn, Error.";
    }

    [McpServerTool(Name = "get_metrics")]
    [Description("Returns pipeline performance metrics: call counts, average/max latency, failure rates per layer.")]
    public string GetMetrics()
    {
        return CodexEngine.Core.MetricsReporter.GenerateReport();
    }

    [McpServerTool(Name = "summarize")]
    [Description("Returns a concise 5-10 line summary of the analysis for a file, saving AI context window space.")]
    public string Summarize(
        [Description("Absolute or project-relative file path to summarize")] string filePath)
    {
        string fullPath = EnsureWithinProjectRoot(filePath);
        if (!File.Exists(fullPath))
            throw new ArgumentException($"File not found: {filePath}");

        string content = File.ReadAllText(fullPath);
        if (_pipeline == null)
            return "Pipeline not available for summarization.";

        var report = _pipeline.ProcessFile(fullPath, content, "local");
        if (report == null) return "Analysis returned no result.";
        RecordMcpNavigation(fullPath, report, content);

        var lines = new List<string>
        {
            $"File: {Path.GetFileName(filePath)}",
            $"Security findings: {report.SecurityFindings.Count}",
            $"Style patterns: {report.DetectedStylePatterns.Count}"
        };

        if (report.SemanticEnrichment != null)
        {
            var se = report.SemanticEnrichment;
            lines.Add($"Declared symbols: {se.TotalNamedSymbols}");
            lines.Add($"References resolved: {se.References.Count(r => r.ResolvedDeclarationName != null)}/{se.References.Count}");
            lines.Add($"Call edges: {se.CallEdges.Count}");
            lines.Add($"Scope depth: {se.MaxScopeDepth}");
            lines.Add($"Analysis confidence: {se.ConfidenceScore:F2}");
        }

        if (report.DataFlowImpact != null)
            lines.Add($"Data flow risk: {report.DataFlowImpact.RiskScore:F2}");

        if (report.SecurityFindings.Count > 0)
        {
            lines.Add("Top findings:");
            foreach (var f in report.SecurityFindings.Take(3))
                lines.Add($"  [{f.Severity}] Line {f.LineNumber}: {f.Description[..Math.Min(60, f.Description.Length)]}");
        }

        return string.Join("\n", lines);
    }

    [McpServerTool(Name = "analyze_diff")]
    [Description("Analyzes differences between old and new code content, returning what changed and any new findings introduced.")]
    public string AnalyzeDiff(
        [Description("Absolute file path")] string filePath,
        [Description("Previous code content")] string oldContent,
        [Description("New code content")] string newContent)
    {
        if (_pipeline == null)
            return "Pipeline not available.";

        var oldReport = _pipeline.ProcessFile(filePath, oldContent, "local");
        var newReport = _pipeline.ProcessFile(filePath, newContent, "local");

        if (oldReport == null || newReport == null)
            return "Failed to analyze one or both versions.";

        var result = new List<string>
        {
            $"Diff analysis for {Path.GetFileName(filePath)}:",
            $"Old symbols: {oldReport.SemanticEnrichment?.TotalNamedSymbols ?? 0} → New: {newReport.SemanticEnrichment?.TotalNamedSymbols ?? 0}",
            $"Old findings: {oldReport.SecurityFindings.Count} → New: {newReport.SecurityFindings.Count}"
        };

        // New findings (not in old version)
        var newFindings = newReport.SecurityFindings
            .Where(nf => !oldReport.SecurityFindings.Any(of => of.RuleId == nf.RuleId && of.LineNumber == nf.LineNumber))
            .ToList();

        if (newFindings.Count > 0)
        {
            result.Add($"⚠️ {newFindings.Count} new finding(s) introduced:");
            foreach (var f in newFindings.Take(5))
                result.Add($"  [{f.Severity}] Line {f.LineNumber}: {f.Description[..Math.Min(60, f.Description.Length)]}");
        }

        // Fixed findings (in old but gone from new)
        var fixedFindings = oldReport.SecurityFindings
            .Where(of => !newReport.SecurityFindings.Any(nf => nf.RuleId == of.RuleId && nf.LineNumber == of.LineNumber))
            .ToList();

        if (fixedFindings.Count > 0)
        {
            result.Add($"✅ {fixedFindings.Count} finding(s) fixed:");
            foreach (var f in fixedFindings.Take(3))
                result.Add($"  Line {f.LineNumber}: {f.Description[..Math.Min(60, f.Description.Length)]}");
        }

        if (newReport.SemanticEnrichment != null && oldReport.SemanticEnrichment != null)
        {
            double oldConf = oldReport.SemanticEnrichment.ConfidenceScore;
            double newConf = newReport.SemanticEnrichment.ConfidenceScore;
            double confDelta = newConf - oldConf;
            result.Add($"Confidence: {oldConf:F2} → {newConf:F2} ({(confDelta >= 0 ? "+" : "")}{confDelta:F2})");
        }

        result.Add($"Summary: {newFindings.Count} new, {fixedFindings.Count} fixed.");
        return string.Join("\n", result);
    }
}
