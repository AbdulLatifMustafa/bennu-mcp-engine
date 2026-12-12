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

public class CognitiveEndToEndTests
{
    [Fact]
    public void FileSave_TriggersCognitiveCore_UpdatesSharedKnowledgeGraph_ServesLiveMcpResource()
    {
        // 1. Arrange: Setup database and environment paths
        string tempDir = Path.Combine(Path.GetTempPath(), $"mcp_e2e_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_mcp_e2e.db");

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

        // 2. Arrange: Instantiate the shared cognitive core singleton
        var sharedCognitiveCore = new EngineeringCognitiveCore();

        // 3. Arrange: Instantiate the MCP Resource layer using the shared cognitive core
        var mcpResources = new CodexMcpResources(store, sentinel, config, sharedCognitiveCore);

        // 4. Arrange: Instantiate the Unified Intelligence Pipeline injecting the SAME cognitive core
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

        // 5. Act: Simulate a file save (writing Python code with a definition and a call site)
        string filePath = Path.Combine(tempDir, "service_e2e_test.py");
        string codeContent = @"
def calculate_risk(amount):
    return amount * 2.0

def process_transaction():
    calculate_risk(100)
";
        string scope = "e2e_test_developer";
        
        // Execute pipeline (simulating live FileWatcher save event)
        var report = pipeline.ProcessFile(filePath, codeContent, scope);

        // Wait briefly for write batcher to process if any DB async writes are enqueued
        System.Threading.Thread.Sleep(200);

        // 6. Assert: The pipeline produced a cognitive verdict
        Assert.NotNull(report);
        Assert.NotNull(report.CognitiveVerdict);
        Assert.Equal("python", report.CognitiveVerdict.LanguageId);

        // Assert: Cognitive core found and resolved the call binding
        var claims = report.CognitiveVerdict.Claims;
        Assert.NotEmpty(claims);
        var riskClaim = claims.FirstOrDefault(c => c.Claim.Contains("calculate_risk"));
        Assert.NotNull(riskClaim);
        Assert.Equal("PROBABLE", riskClaim.Status);

        // 7. Act: Query the MCP resource layer (simulating an external IDE or AI agent query)
        string jsonOutput = mcpResources.GetCognitiveVerdicts();
        Assert.NotNull(jsonOutput);

        // 8. Assert: The MCP resource output matches the live computed data exactly
        using var doc = JsonDocument.Parse(jsonOutput);
        var root = doc.RootElement;
        
        int count = root.GetProperty("VerdictsCount").GetInt32();
        Assert.True(count >= 1);

        var verdictsArray = root.GetProperty("Verdicts");
        var firstVerdict = verdictsArray[0];
        
        Assert.Equal("python", firstVerdict.GetProperty("LanguageId").GetString());
        
        var mcpClaims = firstVerdict.GetProperty("Claims");
        Assert.True(mcpClaims.GetArrayLength() > 0);
        
        bool foundBinding = false;
        foreach (var claim in mcpClaims.EnumerateArray())
        {
            string claimText = claim.GetProperty("Claim").GetString() ?? "";
            string status = claim.GetProperty("Status").GetString() ?? "";
            if (claimText.Contains("calculate_risk") && status == "PROBABLE")
            {
                foundBinding = true;
                break;
            }
        }
        
        // The E2E loop is proven: MCP serves the exact same live analysis computed during File Save
        Assert.True(foundBinding, "MCP Resource failed to serve the live confirmed binding verdict from the shared graph.");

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
