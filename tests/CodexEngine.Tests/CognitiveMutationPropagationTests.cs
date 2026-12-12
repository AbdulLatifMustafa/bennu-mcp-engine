using System;
using System.IO;
using System.Linq;
using System.Text.Json;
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

public class CognitiveMutationPropagationTests
{
    [Fact]
    public void FileMutation_InvalidatesStaleEvidence_PropagatesNewStateToMcp()
    {
        // 1. Arrange: Setup database and environment paths
        string tempDir = Path.Combine(Path.GetTempPath(), $"mcp_mutation_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_mcp_mutation.db");

        var config = new CodexConfig { ProjectPath = tempDir };
        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var store = new TendencyStore(batcher, db);
        var markov = new MarkovBehavior(batcher, db);
        var sentinel = new DebuggingSentinel(config, null, null, batcher, db);
        var snapshotMgr = new SnapshotManager(config, store, sentinel);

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

        var sharedCognitiveCore = new EngineeringCognitiveCore();
        var mcpResources = new CodexMcpResources(store, sentinel, config, sharedCognitiveCore);

        var pipeline = new UnifiedIntelligencePipeline(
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
            projectPath: tempDir,
            causalEngine: causal,
            temporalMiner: miner,
            taskPlanner: taskPlanner,
            blackboard: blackboard,
            planManager: planManager,
            cognitiveCore: sharedCognitiveCore
        );

        string filePath = Path.Combine(tempDir, "service_mutation.py");
        string scope = "mutation_test_developer";

        // ==========================================
        // STEP 1: Execute Version A (Helper exists and is called)
        // ==========================================
        string codeVersionA = @"
def Main():
    Helper()

def Helper():
    pass
";
        var reportA = pipeline.ProcessFile(filePath, codeVersionA, scope);
        System.Threading.Thread.Sleep(100);

        // Fetch MCP output for Version A
        string jsonOutputA = mcpResources.GetCognitiveVerdicts();
        Assert.NotNull(jsonOutputA);

        using var docA = JsonDocument.Parse(jsonOutputA);
        var rootA = docA.RootElement;
        
        // Assert Version A in MCP: Helper is present and PROBABLE
        var verdictsArrayA = rootA.GetProperty("Verdicts");
        Assert.True(verdictsArrayA.GetArrayLength() > 0);
        var claimsA = verdictsArrayA[0].GetProperty("Claims");
        
        bool foundHelperInMcpA = claimsA.EnumerateArray().Any(c => 
            (c.GetProperty("Claim").GetString() ?? "").Contains("Helper"));
        Assert.True(foundHelperInMcpA, "MCP A must contain Helper binding.");

        // ==========================================
        // STEP 2: Execute Version B (Helper call is replaced by UnknownFunction)
        // ==========================================
        string codeVersionB = @"
def Main():
    UnknownFunction()
";
        var reportB = pipeline.ProcessFile(filePath, codeVersionB, scope);
        System.Threading.Thread.Sleep(100);

        // Fetch MCP output for Version B (dynamic query)
        string jsonOutputB = mcpResources.GetCognitiveVerdicts();
        Assert.NotNull(jsonOutputB);

        using var docB = JsonDocument.Parse(jsonOutputB);
        var rootB = docB.RootElement;
        var verdictsArrayB = rootB.GetProperty("Verdicts");
        
        // Assert: Helper binding is completely removed (invalidation check)
        var claimsB = verdictsArrayB[0].GetProperty("Claims");
        bool foundHelperInMcpB = claimsB.EnumerateArray().Any(c => 
            (c.GetProperty("Claim").GetString() ?? "").Contains("Helper"));
        Assert.False(foundHelperInMcpB, "Stale evidence 'Helper' was not invalidated and is still returned by MCP!");

        // Assert: UnknownFunction binding is present and UNPROVEN
        bool foundUnknownInMcpB = claimsB.EnumerateArray().Any(c => 
            (c.GetProperty("Claim").GetString() ?? "").Contains("UnknownFunction") && 
             c.GetProperty("Status").GetString() == "UNPROVEN");
        Assert.True(foundUnknownInMcpB, "MCP B must contain UnknownFunction binding as UNPROVEN.");

        // Assert: MCP B differs from MCP A
        Assert.NotEqual(jsonOutputA, jsonOutputB);

        // Assert: MCP B matches the current knowledge graph singleton state
        var liveVerdicts = sharedCognitiveCore.KnowledgeGraph.GetAllVerdicts();
        Assert.Single(liveVerdicts);
        var liveClaims = liveVerdicts.First().Claims;
        
        bool foundUnknownInLiveGraph = liveClaims.Any(c => 
            c.Claim.Contains("UnknownFunction") && c.Status == "UNPROVEN");
        Assert.True(foundUnknownInLiveGraph, "Live KnowledgeGraph does not match the computed verdicts.");

        // Cleanup
        try
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
        catch { }
    }
}
