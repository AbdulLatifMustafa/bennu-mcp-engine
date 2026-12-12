using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using Microsoft.Data.Sqlite;

namespace CodexEngine.Tests;

public class McpProtocolIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public McpProtocolIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TestFullMcpToolsResourcesAndPromptsExecution()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("FULL MCP PROTOCOL INTERFACE INTEGRATION TEST");
        _output.WriteLine("======================================================================");

        string tempDir = Path.Combine(Path.GetTempPath(), $"mcp_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_mcp.db");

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
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var causal = new CausalInferenceEngine(batcher, db);
        var miner = new TemporalPatternMiner(batcher, db);

        var pipeline = new UnifiedIntelligencePipeline(
            roslyn, polyglot, dataFlow, anomaly, constraint, attention, bayesian,
            episodic, meta, committee, intent, store, vectorCache, thompson, graph, batcher, tempDir);

        var mcpTools = new CodexMcpTools(
            store, markov, snapshotMgr, config,
            pipeline: pipeline, causalEngine: causal, episodicMemory: episodic,
            committeeReasoner: committee, temporalMiner: miner, cascadeSimulator: cascade);

        var mcpResources = new CodexMcpResources(store, sentinel, config);
        var mcpPrompts = new CodexMcpPrompts(snapshotMgr, episodic, miner);

        // Track live logs during MCP calls
        var logOutput = new List<string>();
        Action<string> logHandler = msg => logOutput.Add(msg);

        bool prevGui = EngineLogStream.IsGuiProcess;
        EngineLogStream.IsGuiProcess = true;
        EngineLogStream.OnLog += logHandler;

        try
        {
            // -----------------------------------------------------------------
            // 1. Test MCP Prompts (session_start briefing)
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 1: Testing MCP Prompts (session_start) ---");
            string promptPayload = mcpPrompts.GetSessionStartPrompt();
            _output.WriteLine($"Session Start Prompt Payload Length: {promptPayload.Length} chars");
            Assert.False(string.IsNullOrWhiteSpace(promptPayload));
            Assert.Contains("[Session Snapshot]", promptPayload);

            // -----------------------------------------------------------------
            // 2. Test MCP Resources (tendencies://project, sentinel://struggling, struggling://active-streak)
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 2: Testing MCP Resources ---");
            string tendenciesJson = mcpResources.GetProjectTendencies();
            string strugglesJson = mcpResources.GetStrugglingSignals();
            string streakJson = mcpResources.GetActiveStruggleStreak();

            _output.WriteLine($"Tendencies Resource: {tendenciesJson}");
            _output.WriteLine($"Struggles Resource: {strugglesJson}");
            _output.WriteLine($"Active Streak Resource: {streakJson}");
            Assert.False(string.IsNullOrWhiteSpace(tendenciesJson));
            Assert.False(string.IsNullOrWhiteSpace(strugglesJson));
            Assert.False(string.IsNullOrWhiteSpace(streakJson));

            // -----------------------------------------------------------------
            // 3. Test MCP Tool: remember & recall
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 3: Testing MCP Tools 'remember' & 'recall' ---");
            string scope = "default";
            for (int i = 0; i < 22; i++)
            {
                mcpTools.Remember("prefers_async_await", accepted: true, scope: scope);
            }

            string recallMsg = mcpTools.Recall("prefers_async_await", scope: scope);
            _output.WriteLine($"Recall Result: {recallMsg}");
            Assert.Contains("Probability", recallMsg);

            // -----------------------------------------------------------------
            // 4. Test MCP Tool: get_tendency_profile
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 4: Testing MCP Tool 'get_tendency_profile' ---");
            var profile = mcpTools.GetTendencyProfile(scope);
            _output.WriteLine($"Tendency Profile Count: {profile.Count}");
            Assert.Contains("prefers_async_await", profile.Keys);
            Assert.True(profile["prefers_async_await"] > 0.80);

            // -----------------------------------------------------------------
            // 5. Test MCP Tool: reason_over_code_changes
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 5: Testing MCP Tool 'reason_over_code_changes' ---");
            string originalCode = "public class CustomerService {}";
            string[] candidates = new[] { "public record CustomerService();" };

            var reasoningResult = mcpTools.ReasonOverCodeChanges("CustomerService.cs", originalCode, candidates);
            _output.WriteLine($"Selected Candidate: {reasoningResult.SelectedHypothesisId} (Prob: {reasoningResult.BestProbability:P0})");
            Assert.NotNull(reasoningResult);
            Assert.Equal("Candidate_1", reasoningResult.SelectedHypothesisId);

            // -----------------------------------------------------------------
            // 6. Test MCP Tool: committee_vote
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 6: Testing MCP Tool 'committee_vote' ---");
            string sampleCode = "public record CleanDto(string Id);";
            var voteResult = mcpTools.CommitteeVote("P_SAMPLE_001", sampleCode);
            _output.WriteLine($"Committee Consensus: {(voteResult.FinalApproved ? "APPROVED ✅" : "REJECTED ❌")}");
            Assert.True(voteResult.FinalApproved);

            // -----------------------------------------------------------------
            // 6b. Test MCP Tool: analyze_file_deep (Roslyn Security Audit)
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 6b: Testing MCP Tool 'analyze_file_deep' ---");
            string testCode = """
                using System;
                public class SQLRepo {
                    public void Find(string name) {
                        string query = "SELECT * FROM Users WHERE Name = '" + name + "'"; // SQL Injection!
                    }
                }
                """;
            var analysisReport = mcpTools.AnalyzeFileDeep(Path.Combine(tempDir, "SQLRepo.cs"), testCode);
            _output.WriteLine($"Deep Analysis complete. Security findings: {analysisReport.SecurityFindings.Count}");
            Assert.True(analysisReport.SecurityFindings.Count > 0);

            // -----------------------------------------------------------------
            // 7. Verify live activity stream logs were logged
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 7: Verifying Live Terminal Log Broadcasts ---");
            Assert.Contains(logOutput, l => l.Contains("AI") || l.Contains("get_tendency_profile") || l.Contains("remember") || l.Contains("recall"));
            _output.WriteLine($"Captured {logOutput.Count} live activity log lines during MCP protocol execution!");

            _output.WriteLine("\n✅ All MCP Tools, Resources, and Prompts executed successfully!");
        }
        finally
        {
            EngineLogStream.OnLog -= logHandler;
            EngineLogStream.IsGuiProcess = prevGui;
            try
            {
                SqliteConnection.ClearAllPools();
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch { }
        }
    }

    [Fact]
    public void TestMcpMetadataRegistration_DiscoversAllToolAttributes()
    {
        // Verify class has the correct MCP type attribute
        var toolsType = typeof(CodexMcpTools);
        var toolTypeAttr = toolsType.GetCustomAttributes(false)
            .Any(a => a.GetType().Name == "McpServerToolTypeAttribute");
        
        Assert.True(toolTypeAttr, "CodexMcpTools must be decorated with [McpServerToolType]");

        // Verify that expected tool methods have the [McpServerTool] attribute
        var methods = toolsType.GetMethods();
        var toolMethodsCount = 0;

        string[] expectedTools = new[]
        {
            "get_tendency_profile",
            "get_project_briefing",
            "recall",
            "remember",
            "predict_next_file",
            "inspect_git_changes",
            "reason_over_code_changes",
            "analyze_file_deep",
            "get_causal_effects",
            "get_episodic_memory",
            "committee_vote",
            "mine_workflow_patterns",
            "simulate_refactoring_cascade"
        };

        foreach (var method in methods)
        {
            var attrs = method.GetCustomAttributes(false);
            foreach (var attr in attrs)
            {
                if (attr.GetType().Name == "McpServerToolAttribute")
                {
                    var nameProp = attr.GetType().GetProperty("Name");
                    var toolName = nameProp?.GetValue(attr) as string;
                    if (toolName != null && expectedTools.Contains(toolName))
                    {
                        toolMethodsCount++;
                        
                        // Verify all parameters have a description for the JSON schema
                        var parameters = method.GetParameters();
                        foreach (var param in parameters)
                        {
                            var hasDesc = param.GetCustomAttributes(false)
                                .Any(pa => pa is DescriptionAttribute);
                            Assert.True(hasDesc, $"Parameter '{param.Name}' on tool '{toolName}' must have a Description attribute for JSON-RPC schema.");
                        }
                    }
                }
            }
        }

        _output.WriteLine($"Successfully verified registration of {toolMethodsCount} MCP Server Tools.");
        Assert.Equal(expectedTools.Length, toolMethodsCount);
    }
}
