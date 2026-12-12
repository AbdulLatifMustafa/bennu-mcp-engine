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

namespace CodexEngine.Core;

public partial class UnifiedIntelligencePipeline
{
    private void RunIncrementalGraphInvalidation(string filePath)
    {
        try
        {
            _codeGraph.InvalidateNode(filePath);
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Incremental Graph Invalidation failed: {ex.Message}");
        }
    }

    private void RunSyntaxValidation(string ext, string fileName, string codeContent)
    {
        try
        {
            if (ext == ".cs")
            {
                var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(codeContent);
                var diagnostics = syntaxTree.GetDiagnostics();
                var errors = diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).ToList();
                if (errors.Count > 0)
                {
                    string errorSummary = string.Join("; ", errors.Take(5).Select(e => $"Line {e.Location.GetLineSpan().StartLinePosition.Line + 1}: {e.GetMessage()}"));
                    EngineLogStream.Log($"[SYNTAX ERROR] {fileName} has {errors.Count} C# syntax error(s): {errorSummary}");
                }
            }
            else if (ext == ".py")
            {
                int parens = codeContent.Count(c => c == '(') - codeContent.Count(c => c == ')');
                int brackets = codeContent.Count(c => c == '[') - codeContent.Count(c => c == ']');
                int braces = codeContent.Count(c => c == '{') - codeContent.Count(c => c == '}');
                if (parens != 0 || brackets != 0 || braces != 0)
                {
                    EngineLogStream.Log($"[SYNTAX WARNING] {fileName} has unbalanced delimiters: parens({parens}), brackets({brackets}), braces({braces}).");
                }
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Syntax validation pre-check failed: {ex.Message}");
        }
    }

    private static void RunConnectivityAuditor()
    {
        try
        {
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("UnifiedIntelligencePipeline");
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Auditor tracking invocation failed: {ex.Message}");
        }
    }

    private PolyglotResult? RunLayers1to3(string filePath, string codeContent)
    {
        PolyglotResult? polyglotResult = null;
        try
        {
            polyglotResult = _polyglotAnalyzer.Analyze(filePath, codeContent);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("TreeSitterPolyglotAnalyzer");

            try
            {
                var adapter = _polyglotAnalyzer.Registry.ResolveAdapter(filePath);
                var model = adapter.GetSemanticModel(filePath, codeContent);
                _blackboardBridge?.IngestSemanticModel(model);
            }
            catch (Exception ex)
            {
                EngineLogStream.Log($"CognitiveBlackboardBridge failed to ingest model: {ex.Message}");
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 1-3 (AST/Polyglot) failed: {ex.Message}");
        }
        return polyglotResult;
    }

    private CausalChain? RunLayer4DataFlow(string filePath, string codeContent)
    {
        try
        {
            var result = _dataFlowAnalyzer.AnalyzeChangeImpact(filePath, codeContent, fullFileContent: codeContent);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("DataFlowAnalyzer");
            EngineLogStream.Log($"Layer 4 (DataFlow): Risk Score = {result.RiskScore:F2}, Affected Variables = {result.AffectedVars.Count}.");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 4 (DataFlow) failed: {ex.Message}");
            return null;
        }
    }

    private CausalEffectResult? RunLayer45CausalReasoning(string fileName, string scope, IReadOnlyList<SecurityFinding> allSecurityFindings)
    {
        try
        {
            bool hasSecurityViolation = allSecurityFindings.Count > 0;
            _causalEngine.RecordObservation(fileName, "SecurityViolation", scope, effectObserved: hasSecurityViolation);
            var result = _causalEngine.EvaluateCausalEffect(fileName, "SecurityViolation");
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("CausalInferenceEngine");
            EngineLogStream.Log($"Layer 4.5 (Causal Reasoning): do({fileName}) -> SecurityViolation: do-prob = {result.CausalDoProbability:F2} (True Causation = {result.IsTrueCausation}, Findings = {allSecurityFindings.Count})");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 4.5 (Causal Reasoning) failed: {ex.Message}");
            return null;
        }
    }

    private IReadOnlyList<AnomalyResult> RunLayer5AnomalyDetection(string codeContent)
    {
        try
        {
            var result = _anomalyDetector.DetectAnomalies(codeContent);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("AnomalyDetector");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 5 (Anomaly Detector) failed: {ex.Message}");
            return Array.Empty<AnomalyResult>();
        }
    }

    private ConstraintVerificationResult? RunLayer6Constraints(string ext, string filePath, string codeContent)
    {
        try
        {
            if (ext == ".cs")
            {
                var result = _constraintVerifier.VerifyConstraints(filePath, codeContent);
                EngineLogStream.Log($"Layer 6 (Symbolic Constraints): Invariants Satisfied = {result.AllConstraintsSatisfied}.");
                return result;
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 6 (Symbolic Constraints) failed: {ex.Message}");
        }
        return null;
    }

    private AttentionResult? RunLayer7Attention(IReadOnlyList<string> allStylePatterns)
    {
        try
        {
            if (allStylePatterns.Count > 0)
            {
                return _attentionEngine.ComputeAttention(allStylePatterns);
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 7 (Self-Attention) failed: {ex.Message}");
        }
        return null;
    }

    private List<BayesianBeliefResult> RunLayer8Bayesian(IReadOnlyList<string> allStylePatterns, string scope)
    {
        var bayesianUpdates = new List<BayesianBeliefResult>();
        try
        {
            foreach (var pattern in allStylePatterns)
            {
                var belief = _bayesianEngine.ReviseBelief(pattern, matchesObservation: true);
                bayesianUpdates.Add(belief);
                _tendencyStore.Observe(scope, pattern, accepted: true);
                EngineLogStream.Log($"Layer 8 (Knowledge Model): Belief Revision for '{pattern}' -> Posterior = {belief.PosteriorProbability:F2} (Prior = {belief.PriorProbability:F2})");
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 8 (Bayesian Belief Revision) failed: {ex.Message}");
        }
        return bayesianUpdates;
    }

    private ThompsonSamplingResult? RunLayer85Thompson(string scope)
    {
        try
        {
            var devProfile2 = _tendencyStore.GetTendencyProfile(scope);
            if (devProfile2.Count > 0)
            {
                var candidatesTS = devProfile2
                    .Select(kvp => (Dimension: kvp.Key, Alpha: kvp.Value * 20, Beta: (1.0 - kvp.Value) * 20))
                    .ToList();
                var result = _thompsonSampler.SelectOptimalPreference(candidatesTS);
                CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("ThompsonSamplingLearner");
                EngineLogStream.Log($"Layer 8.5 (Thompson Sampling): Optimal Preference = {result.SelectedDimension}");
                return result;
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 8.5 (Thompson Sampling) failed: {ex.Message}");
        }
        return null;
    }

    private IReadOnlyList<WorkingContextItem> RunLayer9Episodic(string filePath, string contentHash, IReadOnlyList<string> allStylePatterns, IReadOnlyList<SecurityFinding> allSecurityFindings)
    {
        try
        {
            var activeSymbols = allStylePatterns.Concat(allSecurityFindings.Select(f => f.RuleId)).ToList();
            _episodicMemory.PushWorkingContext(filePath, contentHash, activeSymbols);
            var snapshot = _episodicMemory.GetWorkingMemorySnapshot();
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("EpisodicWorkingMemory");
            EngineLogStream.Log($"Layer 9 (Working Memory): {snapshot.Count} items in buffer ({activeSymbols.Count} active symbols pushed).");
            return snapshot;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 9 (Episodic Memory) failed: {ex.Message}");
            return Array.Empty<WorkingContextItem>();
        }
    }

    private TemporalMiningResult? RunLayer95Temporal(IReadOnlyList<WorkingContextItem> workingSnapshot)
    {
        try
        {
            var recentFiles = new List<string>(workingSnapshot.Count);
            foreach (var item in workingSnapshot)
            {
                string fileName = Path.GetFileName(item.FilePath);
                if (recentFiles.Count == 0 || !recentFiles[^1].Equals(fileName, StringComparison.OrdinalIgnoreCase))
                {
                    recentFiles.Add(fileName);
                }
            }
            if (recentFiles.Count > 1)
            {
                _temporalMiner.RecordSessionSequence(recentFiles);
            }
            var result = _temporalMiner.MinePatterns(minSupport: 1);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("TemporalPatternMiner");
            EngineLogStream.Log($"Layer 9.5 (Temporal Memory): {result.TopRecommendation}");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 9.5 (Temporal Memory) failed: {ex.Message}");
            return null;
        }
    }

    private MetaAdaptationResult? RunLayer10Meta(IReadOnlyList<string> allStylePatterns, string scope)
    {
        try
        {
            if (allStylePatterns.Count > 0)
            {
                var devProfile = _tendencyStore.GetTendencyProfile(scope);
                var initialParams = devProfile.Count > 0
                    ? new Dictionary<string, double>(devProfile, StringComparer.OrdinalIgnoreCase)
                    : allStylePatterns.Distinct().ToDictionary(p => p, _ => 0.5, StringComparer.OrdinalIgnoreCase);

                var fewShotObs = allStylePatterns.Select(p => (p, true)).ToList();
                var result = _metaLearner.AdaptFewShot($"session_{DateTime.UtcNow:yyyyMMddHHmm}", initialParams, fewShotObs);
                EngineLogStream.Log($"Layer 10 (Meta-Learning): Adapted {result.AdaptedParameters.Count} params, loss {result.InitialLoss:F3}→{result.AdaptedLoss:F3}.");
                return result;
            }
            else
            {
                EngineLogStream.Log("Layer 10 (Meta-Learning): Skipped (no style patterns in file).");
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 10 (Meta-Learning) failed: {ex.Message}");
        }
        return null;
    }

    private ContrastiveLossResult? RunLayer102Contrastive(MetaAdaptationResult? metaResult, string scope, IReadOnlyList<string> allStylePatterns)
    {
        try
        {
            double[] anchorVec = new double[4] { 0.5, 0.1, 0.8, 0.2 };
            if (metaResult != null && metaResult.AdaptedParameters.Count >= 4)
            {
                var values = metaResult.AdaptedParameters.Values.Take(4).ToArray();
                for (int i = 0; i < 4; i++) anchorVec[i] = values[i];
            }
            else
            {
                var profile = _tendencyStore.GetTendencyProfile(scope);
                if (profile.Count >= 4)
                {
                    var values = profile.Values.Take(4).ToArray();
                    for (int i = 0; i < 4; i++) anchorVec[i] = values[i];
                }
            }

            double[] posVec = (double[])anchorVec.Clone();
            if (allStylePatterns.Count > 0)
            {
                posVec[0] = Math.Clamp(posVec[0] + 0.05, 0.0, 1.0);
            }
            var negVecs = new List<double[]> { new double[4] { 0.1, 0.9, 0.2, 0.8 } };
            var result = _contrastiveLearner.EvaluateContrastiveLoss(anchorVec, posVec, negVecs);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("ContrastiveLearningEngine");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Contrastive Learning Engine failed: {ex.Message}");
            return null;
        }
    }

    private void RunLayer105IntelligentFixer(string filePath, string codeContent, MetaAdaptationResult? metaResult, string scope)
    {
        try
        {
            var profile = metaResult != null && metaResult.AdaptedParameters.Count > 0
                ? metaResult.AdaptedParameters
                : _tendencyStore.GetTendencyProfile(scope);

            foreach (var pair in profile)
            {
                if (pair.Value > 0.8)
                {
                    var proposal = _intelligentFixer.ProposeFix(filePath, codeContent, pair.Key, scope);
                    if (proposal.BuildPassed)
                    {
                        EngineLogStream.Log($"[IntelligentFixer] Proposed AST refactoring for '{pair.Key}' with Edit Cost: {proposal.AstEditCost:F1}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"[IntelligentFixer] ProposeFix failed: {ex.Message}");
        }
    }

    private CommitteeDecisionResult? RunLayer11Committee(string filePath, string codeContent, ContrastiveLossResult? contrastiveLossRes)
    {
        try
        {
            var committeeResult = _committee.EvaluateProposal(filePath, codeContent, filePath);

            if (contrastiveLossRes != null && contrastiveLossRes.InfoNceLoss > 0.5)
            {
                double penalty = (contrastiveLossRes.InfoNceLoss - 0.5) * 0.2;
                double newScore = Math.Clamp(committeeResult.WeightedApprovalScore - penalty, 0.0, 1.0);
                bool newApproved = newScore >= 0.50 && !committeeResult.ConsensusSummary.Contains("Security Veto Triggered: True");
                
                committeeResult = committeeResult with 
                { 
                    WeightedApprovalScore = newScore,
                    FinalApproved = newApproved,
                    ConsensusSummary = committeeResult.ConsensusSummary + $"\n* Style Contrastive Loss Penalty: -{penalty:P0} (Loss: {contrastiveLossRes.InfoNceLoss:F3})"
                };
            }

            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("MultiAgentCommitteeReasoner");
            EngineLogStream.Log($"Layer 11 (Committee): Verdict = {(committeeResult.FinalApproved ? "APPROVED" : "REJECTED")} (Score: {committeeResult.WeightedApprovalScore:P0}).");
            return committeeResult;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 11 (Committee Decision) failed: {ex.Message}");
            return null;
        }
    }

    private HierarchicalPlanResult? RunLayer115HTN(string fileName, string filePath, ThompsonSamplingResult? thompsonResult)
    {
        try
        {
            var taskPlan = _taskPlanner.CreatePlan($"Refactor {fileName}", new[] { filePath }, thompsonResult?.SelectedDimension);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("HierarchicalTaskPlanner");
            EngineLogStream.Log($"Layer 11.5 (Decision Engine): Created HTN Plan '{taskPlan.GoalTitle}' with {taskPlan.TotalTasks} subtasks. Progress: {taskPlan.ProgressPercentage:P0}");
            return taskPlan;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 11.5 (Decision Engine) failed: {ex.Message}");
            return null;
        }
    }

    private IntentRecognitionResult? RunLayer12Intent(IReadOnlyList<string> allStylePatterns, IReadOnlyList<SecurityFinding> allSecurityFindings, string codeContent)
    {
        try
        {
            string diffHint = string.Join(" ", allStylePatterns.Concat(allSecurityFindings.Select(f => f.Description)));
            var intentResult = _intentRecognizer.ClassifyIntent(diffHint + " " + codeContent);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("IntentRecognizer");
            EngineLogStream.Log($"Layer 12 (Intent): Recognized '{intentResult.PrimaryIntent}' ({intentResult.Confidence:P0} confidence).");
            return intentResult;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 12 (Intent Recognition) failed: {ex.Message}");
            return null;
        }
    }

    private static void RunCodeGraphAuditor()
    {
        try
        {
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("CodeGraphAnalyzer");
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Code Graph Auditor failed: {ex.Message}");
        }
    }

    private CognitiveReasoningResult? RunCognitiveReasoning(string codeContent, IReadOnlyList<string> allStylePatterns, string scope)
    {
        try
        {
            var candidates = new List<(string Id, string Description, string Code, IReadOnlyList<string> Features)>
            {
                ("hyp_current", "Current implementation", codeContent, allStylePatterns),
                ("hyp_optimized", "Optimized pattern matching", codeContent + "\n# Optimized", allStylePatterns.Concat(new[] { "pattern_matching" }).ToList())
            };
            var devTendencyProfile = _tendencyStore.GetTendencyProfile(scope);
            var result = _cognitiveReasoningEngine.ReasonOverHypotheses(codeContent, candidates, devTendencyProfile);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("CognitiveReasoningEngine");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Cognitive Reasoning Engine failed: {ex.Message}");
            return null;
        }
    }

    private PredictiveCodingResult? RunPredictiveCoder(string codeContent)
    {
        try
        {
            string snippetForPrediction = codeContent.Length > 100 ? codeContent[..100] : codeContent;
            var result = _predictiveCoder.ProcessTokenPrediction(snippetForPrediction, "void");
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("BidirectionalPredictiveCoder");
            return result;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Bidirectional Predictive Coder failed: {ex.Message}");
            return null;
        }
    }

    private void RunVectorCacheStore(string filePath, string codeContent)
    {
        try
        {
            _vectorCache.Store(filePath, codeContent);
            CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("LocalVectorSemanticCache");
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Vector Cache Store failed: {ex.Message}");
        }
    }

    private void RunPersistence(string filePath, string codeContent, string contentHash, IReadOnlyList<string> allStylePatterns, IReadOnlyList<SecurityFinding> allSecurityFindings, SemanticEnrichment? semanticEnrichment, CausalChain? dataFlowImpact, CommitteeDecisionResult? committeeResult, IntentRecognitionResult? intentResult, DateTime now, string fileName, UnifiedIntelligenceReport? fullReport = null)
    {
        try
        {
            string contentHashForCache = ShortHasher.ComputeShortHash(codeContent);
            string? semEnrichJson = semanticEnrichment != null
                ? JsonSerializer.Serialize(semanticEnrichment)
                : null;
            string? fullReportJson = fullReport != null
                ? JsonSerializer.Serialize(fullReport)
                : null;
            int analysisVersion = GetCacheVersion();
            _writeBatcher?.Enqueue(new UpsertFileAnalysisCacheOp(
                _projectPath,
                filePath,
                contentHashForCache,
                dataFlowImpact?.RiskScore ?? 0.0,
                JsonSerializer.Serialize(allSecurityFindings.Select(f => new { f.RuleId, f.Description, f.LineNumber, f.Severity }).ToList()),
                JsonSerializer.Serialize(allStylePatterns),
                semEnrichJson,
                analysisVersion,
                committeeResult?.FinalApproved == true ? "APPROVED" : "REJECTED",
                committeeResult?.WeightedApprovalScore ?? 0.0,
                intentResult?.PrimaryIntent.ToString() ?? "Unknown",
                now,
                fullReportJson
            ));
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Failed to persist analysis cache: {ex.Message}");
        }
    }

    private void RunBlackboardWrite(string filePath, string fileName, string contentHash, CausalChain? dataFlowImpact, DateTime now)
    {
        try
        {
            if (_blackboard != null)
            {
                string evidenceId = Guid.NewGuid().ToString("N")[..8];
                var ev = new Evidence(evidenceId, "UnifiedPipeline", filePath, $"{{\"hash\":\"{contentHash}\"}}", now);
                _blackboard.AddEvidence(ev);

                string obsId = Guid.NewGuid().ToString("N")[..8];
                var obs = new Observation(obsId, evidenceId, $"File '{fileName}' was modified.", dataFlowImpact?.RiskScore ?? 0.0, now);
                _blackboard.AddObservation(obs);

                var edge = new ProvenanceEdge(Guid.NewGuid().ToString("N")[..8], evidenceId, obsId, "ProducedBy", now);
                _blackboard.AddProvenanceEdge(edge);
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Failed to write to Blackboard: {ex.Message}");
        }
    }

    private void RunPlanManagerTrigger(string fileName, IntentRecognitionResult? intentResult, DateTime now)
    {
        try
        {
            if (_planManager != null && intentResult != null && intentResult.PrimaryIntent.ToString().Contains("Optimization"))
            {
                var goalId = Guid.NewGuid().ToString("N")[..8];
                var goal = new Goal(goalId, $"Optimize {fileName} Performance", "Active", now);
                var planActions = new List<ExecutableAction>
                {
                    new ExecutableAction(Guid.NewGuid().ToString("N")[..8], goalId, "Build", _projectPath, "", false)
                };

                _ = _planManager.ExecutePlanAsync(goal, planActions, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Failed to trigger active plan execution: {ex.Message}");
        }
    }

    private EngineeringVerdict? RunLayer13CognitiveCore(string filePath, string ext, string codeContent, ConstraintVerificationResult? constraintResult, IReadOnlyList<AnomalyResult> anomalies, CausalChain? dataFlowImpact)
    {
        if (_cognitiveCore == null) return null;

        try
        {
            if (constraintResult != null)
            {
                _cognitiveCore.ObservationStore.Record(new RuntimeObservation(
                    filePath,
                    "SymbolicConstraintVerifier",
                    wasInvoked: true,
                    returnedSuccess: constraintResult.AllConstraintsSatisfied,
                    "PIPELINE_EXECUTION"
                ));
            }

            foreach (var anomaly in anomalies)
            {
                _cognitiveCore.ObservationStore.Record(new RuntimeObservation(
                    filePath,
                    "AnomalyDetector",
                    wasInvoked: true,
                    returnedSuccess: !anomaly.IsAnomaly,
                    "PIPELINE_EXECUTION"
                ));
            }

            if (dataFlowImpact != null)
            {
                _cognitiveCore.ObservationStore.Record(new RuntimeObservation(
                    filePath,
                    "DataFlowAnalyzer",
                    wasInvoked: true,
                    returnedSuccess: dataFlowImpact.RiskScore < 0.5,
                    "PIPELINE_EXECUTION"
                ));
            }

            string lang = ext == ".cs" ? "csharp" : (ext == ".py" ? "python" : (ext == ".ts" ? "typescript" : (ext == ".js" ? "javascript" : (ext == ".rs" ? "rust" : (ext == ".go" ? "go" : "generic")))));
            var cognitiveVerdict = _cognitiveCore.AnalyzeCode(lang, filePath, codeContent);
            _cognitiveCore.CorrelateWithRuntime(filePath, cognitiveVerdict);
            EngineLogStream.Log($"Layer 13 (Cognitive Core): Built correlated verdict. Claims: {cognitiveVerdict.Claims.Count}, Final Status: {cognitiveVerdict.FinalStatus}");
            return cognitiveVerdict;
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 13 (Cognitive Core) failed: {ex.Message}");
            return null;
        }
    }

    private void RunLayer17CodeGraph(string filePath, IReadOnlyList<string> allStylePatterns, SemanticEnrichment? semanticEnrichment)
    {
        try
        {
            if (semanticEnrichment != null)
            {
                foreach (var decl in semanticEnrichment.Declarations)
                {
                    _codeGraph.RegisterSymbolDeclaration(decl.Name, filePath);
                }

                bool crossFileRegistered = false;
                foreach (var call in semanticEnrichment.CallEdges)
                {
                    string? targetFile = _codeGraph.ResolveSymbolFile(call.CalleeName);
                    if (targetFile != null && !targetFile.Equals(filePath, StringComparison.OrdinalIgnoreCase))
                    {
                        _codeGraph.AddDependency(filePath, targetFile);
                        crossFileRegistered = true;
                    }
                }

                if (!crossFileRegistered)
                {
                    var importedSymbols = allStylePatterns.Take(3).ToList();
                    foreach (var sym in importedSymbols)
                    {
                        _codeGraph.AddDependency(filePath, sym);
                    }
                }
            }
            else if (_cognitiveCore != null)
            {
                var declarations = _cognitiveCore.KnowledgeGraph.EvidenceGraph.GetAllEvidences()
                    .OfType<DeclarationEvidence>()
                    .Where(e => e.SourceFile.Equals(filePath, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var decl in declarations)
                {
                    _codeGraph.RegisterSymbolDeclaration(decl.SymbolName, filePath);
                }

                var calls = _cognitiveCore.KnowledgeGraph.EvidenceGraph.GetAllEvidences()
                    .OfType<CallEvidence>()
                    .Where(e => e.SourceFile.Equals(filePath, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                bool crossFileRegistered = false;
                foreach (var call in calls)
                {
                    string? targetFile = _codeGraph.ResolveSymbolFile(call.CalleeName);
                    if (targetFile != null && !targetFile.Equals(filePath, StringComparison.OrdinalIgnoreCase))
                    {
                        _codeGraph.AddDependency(filePath, targetFile);
                        crossFileRegistered = true;
                    }
                }

                if (!crossFileRegistered)
                {
                    var importedSymbols = allStylePatterns.Take(3).ToList();
                    foreach (var sym in importedSymbols)
                    {
                        _codeGraph.AddDependency(filePath, sym);
                    }
                }
            }
            else
            {
                var importedSymbols = allStylePatterns.Take(3).ToList();
                foreach (var sym in importedSymbols)
                {
                    _codeGraph.AddDependency(filePath, sym);
                }
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"Layer 17 (Code Graph Update) failed: {ex.Message}");
        }
    }
}
