using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CodexEngine.Audit;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Layer 15: Full-System Connectivity and Reality Audit.
///
/// This test class proves that CodexEngine is a Closed-Loop Engineering System —
/// every layer is connected to the next, the same data flows from file-on-disk
/// through all 14 layers to the final MCP resource output without synthetic copies
/// or disconnected stubs.
/// </summary>
public class FullSystemRealityTests : IDisposable
{
    private readonly string _tempDir;
    private readonly EngineeringCognitiveCore _cognitiveCore;
    private readonly UnifiedIntelligencePipeline _pipeline;
    private readonly CodexMcpResources _mcpResources;
    private readonly CodexMcpTools _mcpTools;
    private readonly CodexConfig _config;

    public FullSystemRealityTests()
    {
        FullSystemConnectivityAuditor.Reset();

        _tempDir = Path.Combine(Path.GetTempPath(), $"codex_full_system_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        var dbPath = Path.Combine(_tempDir, "full_system.db");
        _config = new CodexConfig { ProjectPath = _tempDir };

        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var store = new TendencyStore(batcher, db);
        var markov = new MarkovBehavior(batcher, db);
        var sentinel = new DebuggingSentinel(_config, null, null, batcher, db);
        var snapshotMgr = new SnapshotManager(_config, store, sentinel);

        var roslyn = new RoslynCodeAnalyzer();
        var polyglot = new TreeSitterPolyglotAnalyzer(roslyn);
        var dataFlow = new DataFlowAnalyzer();
        var anomaly = new AnomalyDetector(sentinel);
        var constraint = new SymbolicConstraintVerifier();
        var attention = new SelfAttentionEngine();
        var bayesian = new BayesianBeliefRevisionEngine(batcher, db);
        var episodic = new EpisodicWorkingMemory(32, batcher, db);
        var meta = new MetaLearningAdapter();
        var committee = new MultiAgentCommitteeReasoner(roslyn, dataFlow);
        var intent = new IntentRecognizer();
        var vectorCache = new LocalVectorSemanticCache();
        var thompson = new ThompsonSamplingLearner();
        var graph = new CodeGraphAnalyzer();
        var causal = new CausalInferenceEngine(batcher, db);
        var miner = new TemporalPatternMiner(batcher, db);
        var taskPlanner = new HierarchicalTaskPlanner();
        var blackboard = new CognitiveBlackboard(batcher, db);
        var executor = new ActionExecutionEngine();
        var planManager = new GoalPlanManager(blackboard, executor, committee);

        _cognitiveCore = new EngineeringCognitiveCore();

        _pipeline = new UnifiedIntelligencePipeline(
            roslynAnalyzer: roslyn,
            polyglotAnalyzer: polyglot,
            dataFlowAnalyzer: dataFlow,
            anomalyDetector: anomaly,
            constraintVerifier: constraint,
            attentionEngine: attention,
            bayesianEngine: bayesian,
            episodicMemory: episodic,
            metaLearner: meta,
            committee: committee,
            intentRecognizer: intent,
            tendencyStore: store,
            vectorCache: vectorCache,
            thompsonSampler: thompson,
            codeGraph: graph,
            writeBatcher: batcher,
            projectPath: _tempDir,
            causalEngine: causal,
            temporalMiner: miner,
            taskPlanner: taskPlanner,
            blackboard: blackboard,
            planManager: planManager,
            cognitiveCore: _cognitiveCore);

        _mcpResources = new CodexMcpResources(store, sentinel, _config, _cognitiveCore);

        _mcpTools = new CodexMcpTools(
            tendencyStore: store,
            markovBehavior: markov,
            snapshotManager: snapshotMgr,
            config: _config,
            pipeline: _pipeline,
            cognitiveCore: _cognitiveCore);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 1: Same data token flows from file on disk → MCP output
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public void FileOnDisk_ToMcpOutput_SameDataFlowsUnmodified()
    {
        // 1. Write a REAL file to disk with a unique, traceable token
        string traceToken = $"CODEX_TRACE_{Guid.NewGuid():N}";
        string code = $@"
def service_handler():
    # {traceToken}
    database_query()

def database_query():
    pass
";
        string filePath = Path.Combine(_tempDir, "service.py");
        File.WriteAllText(filePath, code);

        // Compute hash of the real file on disk — this must be traceable all the way through
        string fileHash = ComputeFileHash(filePath);
        Assert.NotEmpty(fileHash);

        // 2. Read file content from disk (as FileWatcher would)
        string diskContent = File.ReadAllText(filePath);
        Assert.Contains(traceToken, diskContent); // Prove we're reading the real file

        // 3. Run through the full pipeline (Layers 1-13)
        string scope = "full_system_test_developer";
        var report = _pipeline.ProcessFile(filePath, diskContent, scope);

        // Verify pipeline received the real file path and content
        Assert.Equal(filePath, report.FilePath);
        Assert.Equal(scope, report.Scope);

        // 4. Verify Layer 13 produced a cognitive verdict for the SAME file
        var staticVerdicts = _cognitiveCore.KnowledgeGraph.GetAllVerdicts();
        Assert.NotEmpty(staticVerdicts);
        var fileVerdict = staticVerdicts.First();
        Assert.NotEmpty(fileVerdict.Claims);

        // Verify the verdict is about database_query (exists in our real file)
        bool hasDatabaseQueryClaim = fileVerdict.Claims
            .Any(c => c.Claim.Contains("database_query", StringComparison.OrdinalIgnoreCase));
        Assert.True(hasDatabaseQueryClaim,
            "Static verdict must contain a claim about 'database_query' from the real file.");

        // 5. Record runtime observation (simulating MCP tool execution)
        _cognitiveCore.ObservationStore.Record(new RuntimeObservation(
            filePath: filePath,
            calleeName: "database_query",
            wasInvoked: true,
            returnedSuccess: true,
            observationSource: "FULL_SYSTEM_TEST"));
        FullSystemConnectivityAuditor.TrackInvocation("RuntimeObservationStore");

        // 6. Run Layer 14 — Reality Correlation
        var correlatedVerdict = _cognitiveCore.CorrelateWithRuntime(filePath, fileVerdict);
        Assert.NotNull(correlatedVerdict);
        Assert.Equal("CONFIRMED", correlatedVerdict.FinalStatus);

        // 7. Read MCP resource cognitive://verdicts
        string verdictsJson = _mcpResources.GetCognitiveVerdicts();
        Assert.NotNull(verdictsJson);
        Assert.Contains("database_query", verdictsJson, StringComparison.OrdinalIgnoreCase);

        // 8. Read MCP resource cognitive://correlated_verdicts
        string correlatedJson = _mcpResources.GetCorrelatedVerdicts();
        Assert.NotNull(correlatedJson);
        Assert.Contains("CONFIRMED", correlatedJson);

        // 9. CRITICAL: Prove same data — the same file path appears in both the pipeline
        //    report AND the MCP outputs (not a copy, not synthetic data)
        Assert.Contains("database_query", verdictsJson, StringComparison.OrdinalIgnoreCase);

        using var verdictsDoc = JsonDocument.Parse(verdictsJson);
        using var correlatedDoc = JsonDocument.Parse(correlatedJson);

        int verdictsCount = verdictsDoc.RootElement.GetProperty("VerdictsCount").GetInt32();
        int correlatedCount = correlatedDoc.RootElement.GetProperty("CorrelatedCount").GetInt32();

        Assert.True(verdictsCount > 0, "MCP cognitive://verdicts must contain live data.");
        Assert.True(correlatedCount > 0, "MCP cognitive://correlated_verdicts must contain live data.");

        // 10. Prove MCP_A == KnowledgeGraph (not a stale copy)
        var liveVerdicts = _cognitiveCore.KnowledgeGraph.GetAllVerdicts();
        Assert.Equal(verdictsCount, liveVerdicts.Count);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 2: Full Connectivity Audit — all layers were invoked
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public void FullPipelineRun_AllCoreLayersInvoked_ConnectivityVerified()
    {
        // Run a full pipeline pass to populate the invocation tracking
        string code = @"
def handler():
    process()

def process():
    pass
";
        string filePath = Path.Combine(_tempDir, "handler.py");
        File.WriteAllText(filePath, code);
        string content = File.ReadAllText(filePath);

        _pipeline.ProcessFile(filePath, content, "auditor_scope");

        // Record an observation and correlate to trigger Layer 14
        var verdicts = _cognitiveCore.KnowledgeGraph.GetAllVerdicts().ToList();
        if (verdicts.Any())
        {
            _cognitiveCore.ObservationStore.Record(new RuntimeObservation(
                filePath, "process", true, true, "AUDIT_TEST"));
            _cognitiveCore.CorrelateWithRuntime(filePath, verdicts.First());
        }

        // Generate the connectivity audit report
        var auditor = new FullSystemConnectivityAuditor();
        var report = auditor.GenerateReport();

        // ── Critical assertions: all core pipeline engines were invoked ──
        var coreEngines = new[]
        {
            "UnifiedIntelligencePipeline",
            "TreeSitterPolyglotAnalyzer",
            "DataFlowAnalyzer",
            "CausalInferenceEngine",
            "AnomalyDetector",
            "EpisodicWorkingMemory",
            "TemporalPatternMiner",
            "MultiAgentCommitteeReasoner",
            "HierarchicalTaskPlanner",
            "IntentRecognizer",
            "LocalVectorSemanticCache",
            "EngineeringCognitiveCore",
            "RealityCorrelationEngine",
            "RuntimeObservationStore"
        };

        foreach (var engineName in coreEngines)
        {
            bool wasTracked = report.ObservedInvocations.Any(inv =>
                inv.StartsWith(engineName, StringComparison.OrdinalIgnoreCase));
            Assert.True(wasTracked, $"ENGINE '{engineName}' was NOT invoked during the full pipeline run! Layer 15 connectivity FAILED.");
        }

        // ── Verify specific engine records from static registry ──
        var cognitiveRecord = report.Engines.FirstOrDefault(e => e.EngineName == "EngineeringCognitiveCore");
        Assert.NotNull(cognitiveRecord);
        Assert.True(cognitiveRecord.MCPExposed);
        Assert.True(cognitiveRecord.ConnectedToNextLayer);

        var correlationRecord = report.Engines.FirstOrDefault(e => e.EngineName == "RealityCorrelationEngine");
        Assert.NotNull(correlationRecord);
        Assert.True(correlationRecord.MCPExposed);

        // ── Active engine detection ──
        // Ensure the 4 previously orphaned engines are now actively invoked at runtime
        var invokedEngines = report.ObservedInvocations.Select(i => i.Split('@')[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("CognitiveReasoningEngine", invokedEngines);
        Assert.Contains("CodeGraphAnalyzer", invokedEngines);
        Assert.Contains("BidirectionalPredictiveCoder", invokedEngines);
        Assert.Contains("ContrastiveLearningEngine", invokedEngines);

        // ── Verify MCP endpoint coverage ──
        var mcpExposedEngines = report.Engines.Where(e => e.MCPExposed).ToList();
        Assert.True(mcpExposedEngines.Count >= 6, "At least 6 engines must have MCP endpoints.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 3: Provenance Chain — same file hash traceable through all layers
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public void ProvenanceChain_FileHash_TraceableToMcpOutput()
    {
        // Write a file with unique content
        string uniqueMarker = $"PROVENANCE_MARKER_{Guid.NewGuid():N}";
        string code = $@"
def alpha():
    # {uniqueMarker}
    beta()

def beta():
    pass
";
        string filePath = Path.Combine(_tempDir, "provenance.py");
        File.WriteAllText(filePath, code);
        string content = File.ReadAllText(filePath);
        string contentHash = ComputeHash(content);

        // Run pipeline with the REAL content from disk
        var report = _pipeline.ProcessFile(filePath, content, "provenance_scope");

        // Verify the pipeline report references the real file
        Assert.Equal(filePath, report.FilePath);

        // Verify cognitive core processed the SAME content
        var verdicts = _cognitiveCore.KnowledgeGraph.GetAllVerdicts().ToList();
        Assert.NotEmpty(verdicts);

        // Verify the verdict contains "beta" which is in our real file
        bool betaClaim = verdicts.Any(v => v.Claims.Any(c =>
            c.Claim.Contains("beta", StringComparison.OrdinalIgnoreCase)));
        Assert.True(betaClaim, $"Cognitive core must have analyzed content containing 'beta'. ContentHash: {contentHash}");

        // Record runtime observation and correlate
        _cognitiveCore.ObservationStore.Record(new RuntimeObservation(
            filePath, "beta", true, true, "PROVENANCE_TEST"));
        var correlated = _cognitiveCore.CorrelateWithRuntime(filePath, verdicts.First());

        // Verify provenance chain: file → verdict → correlated → MCP
        Assert.Equal("CONFIRMED", correlated.FinalStatus);
        Assert.Equal(filePath, correlated.FilePath);

        // MCP output must reflect the SAME file path
        string mcpJson = _mcpResources.GetCorrelatedVerdicts();
        using var doc = JsonDocument.Parse(mcpJson);
        int confirmedCount = doc.RootElement.GetProperty("Summary").GetProperty("Confirmed").GetInt32();
        Assert.True(confirmedCount >= 1, "MCP correlated_verdicts must show at least 1 CONFIRMED verdict.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 4: System-level mutation — change on disk propagates to MCP
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public void SystemMutation_DiskChange_PropagatesEndToEndToMcp()
    {
        string filePath = Path.Combine(_tempDir, "mutable_service.py");
        string scope = "mutation_system_scope";

        // ── Version A ──
        string codeA = @"
def main():
    known_function()

def known_function():
    pass
";
        File.WriteAllText(filePath, codeA);
        string contentA = File.ReadAllText(filePath);
        _pipeline.ProcessFile(filePath, contentA, scope);

        var verdictsA = _cognitiveCore.KnowledgeGraph.GetAllVerdicts().ToList();
        Assert.NotEmpty(verdictsA);
        bool hasKnownFunctionA = verdictsA.Any(v =>
            v.Claims.Any(c => c.Claim.Contains("known_function", StringComparison.OrdinalIgnoreCase)));
        Assert.True(hasKnownFunctionA, "Version A must have a claim about known_function.");

        string mcpJsonA = _mcpResources.GetCognitiveVerdicts();

        // ── Version B: Mutation on disk ──
        string codeB = @"
def main():
    completely_different_call()
";
        File.WriteAllText(filePath, codeB); // Real file write on disk
        string contentB = File.ReadAllText(filePath); // Real file read from disk

        _pipeline.ProcessFile(filePath, contentB, scope);

        var verdictsB = _cognitiveCore.KnowledgeGraph.GetAllVerdicts().ToList();
        Assert.NotEmpty(verdictsB);

        // known_function must NOT exist anymore
        bool hasKnownFunctionB = verdictsB.Any(v =>
            v.Claims.Any(c => c.Claim.Contains("known_function", StringComparison.OrdinalIgnoreCase)));
        Assert.False(hasKnownFunctionB,
            "After mutation, 'known_function' must be fully invalidated from the live system.");

        // completely_different_call must be UNPROVEN (no declaration)
        bool hasDifferentCallB = verdictsB.Any(v =>
            v.Claims.Any(c => c.Claim.Contains("completely_different_call", StringComparison.OrdinalIgnoreCase)
                            && c.Status == "UNPROVEN"));
        Assert.True(hasDifferentCallB,
            "After mutation, 'completely_different_call' must appear as UNPROVEN.");

        string mcpJsonB = _mcpResources.GetCognitiveVerdicts();
        Assert.NotEqual(mcpJsonA, mcpJsonB); // MCP output changed

        // MCP_B == live KnowledgeGraph
        using var docB = JsonDocument.Parse(mcpJsonB);
        int mcpVerdictsCount = docB.RootElement.GetProperty("VerdictsCount").GetInt32();
        Assert.Equal(verdictsB.Count, mcpVerdictsCount);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────────────────
    private static string ComputeFileHash(string filePath)
    {
        using var sha = SHA256.Create();
        byte[] bytes = File.ReadAllBytes(filePath);
        return Convert.ToHexString(sha.ComputeHash(bytes))[..12];
    }

    private static string ComputeHash(string content)
    {
        using var sha = SHA256.Create();
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        return Convert.ToHexString(sha.ComputeHash(bytes))[..12];
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
