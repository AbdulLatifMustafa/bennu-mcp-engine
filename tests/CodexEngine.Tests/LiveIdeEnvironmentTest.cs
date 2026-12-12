using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;

namespace CodexEngine.Tests;

/// <summary>
/// Simulates an active AI-powered IDE environment connecting to Codex Engine.
/// Verifies real-time workspace file watching, Roslyn AST parsing, cybersecurity auditing,
/// statistical tendency learning, and MCP Tool/Resource/Prompt interactions.
/// </summary>
public class LiveIdeEnvironmentTest : IDisposable
{
    private readonly string _workspaceDir;
    private readonly string _dbPath;
    private readonly Database _database;
    private readonly WriteBatcher _writeBatcher;
    private readonly IgnoreFilter _ignoreFilter;
    private readonly TendencyStore _tendencyStore;
    private readonly MarkovBehavior _markovBehavior;
    private readonly DebuggingSentinel _sentinel;
    private readonly SnapshotManager _snapshotManager;
    private readonly RoslynCodeAnalyzer _roslynAnalyzer;
    private readonly CodexConfig _config;

    public LiveIdeEnvironmentTest()
    {
        _workspaceDir = Path.Combine(Path.GetTempPath(), $"live_ide_workspace_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_workspaceDir);

        _dbPath = Path.Combine(_workspaceDir, "codex_live.db");
        _config = new CodexConfig { ProjectPath = _workspaceDir };
        _database = new Database(_dbPath);
        _writeBatcher = new WriteBatcher(_database);
        _ignoreFilter = new IgnoreFilter(_config);
        _tendencyStore = new TendencyStore(_writeBatcher, _database);
        _markovBehavior = new MarkovBehavior(_writeBatcher, _database);
        _sentinel = new DebuggingSentinel();
        _snapshotManager = new SnapshotManager(_config, _tendencyStore, _sentinel);
        _roslynAnalyzer = new RoslynCodeAnalyzer();
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_workspaceDir))
            {
                Directory.Delete(_workspaceDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public async Task SimulateRealIdeSession_FullMcpAndSecurityFlow()
    {
        // =========================================================================
        // STEP 1: Simulate IDE Startup & Ingesting Session Start Prompt Context
        // =========================================================================
        var initialSnapshot = _snapshotManager.CreateSnapshot();
        Assert.NotNull(initialSnapshot);
        Assert.Equal(_workspaceDir, initialSnapshot.ProjectPath);

        // =========================================================================
        // STEP 2: Simulate User Editing C# Source Files in the IDE Workspace
        // =========================================================================
        string file1 = Path.Combine(_workspaceDir, "AuthService.cs");
        string file2 = Path.Combine(_workspaceDir, "AuthServiceTests.cs");

        string file1Code = """
            using System.Threading.Tasks;
            using System.Security.Cryptography;

            namespace SecurityApp;

            public record UserCredentials(string Username, string Password);

            public class AuthService
            {
                // Cybersecurity Vulnerability 1: Hardcoded AWS Secret
                private const string SecretKey = "AKIAIOSFODNN7EXAMPLE_SECRET_KEY";

                public async Task<bool> AuthenticateUserAsync(UserCredentials creds)
                {
                    await Task.Delay(1);
                    
                    // Cybersecurity Vulnerability 2: SQL Injection concatenation
                    string query = "SELECT * FROM Users WHERE Name = '" + creds.Username + "'";
                    ExecuteQuery(query);

                    // Cybersecurity Vulnerability 3: Insecure MD5 hashing algorithm
                    var md5 = MD5.Create();

                    return true;
                }

                private void ExecuteQuery(string sql) { }
            }
            """;

        await File.WriteAllTextAsync(file1, file1Code);
        _snapshotManager.UpdateActiveFile(file1);

        // Run Roslyn AST & Security analysis as FileWatcher does
        var analysis = _roslynAnalyzer.AnalyzeCode(file1Code);
        Assert.Contains("prefers_async_await", analysis.StylePatterns);
        Assert.Contains("prefers_record_types", analysis.StylePatterns);

        Assert.Equal(3, analysis.SecurityFindings.Count);
        foreach (var finding in analysis.SecurityFindings)
        {
            _sentinel.ReportStruggle(file1, $"[{finding.RuleId}] Line {finding.LineNumber}: {finding.Description}");
        }

        // Simulate Developer navigating to Test File
        await File.WriteAllTextAsync(file2, "// Test implementation");
        _snapshotManager.UpdateActiveFile(file2);
        _markovBehavior.RecordTransition(file1, file2);

        // =========================================================================
        // STEP 3: Record Developer Preference Observations & Test Noise Filtering
        // =========================================================================
        string scope = CodexConfig.ResolveDeveloperScope(_workspaceDir, _config);
        for (int i = 0; i < 25; i++)
        {
            _tendencyStore.Observe(scope, "prefers_async_await", accepted: true);
        }
        for (int i = 0; i < 5; i++)
        {
            _tendencyStore.Observe(scope, "prefers_verbose_syntax", accepted: true);
        }

        // Allow WriteBatcher to flush
        await Task.Delay(50);

        // =========================================================================
        // STEP 4: Test MCP Tools (get_tendency_profile, predict_next_file, analyze_file_deep, etc.)
        // =========================================================================
        var polyglot = new TreeSitterPolyglotAnalyzer(_roslynAnalyzer);
        var dataFlow = new DataFlowAnalyzer();
        var anomaly = new AnomalyDetector(_sentinel);
        var constraint = new SymbolicConstraintVerifier();
        var attention = new SelfAttentionEngine();
        var bayesian = new BayesianBeliefRevisionEngine();
        var episodic = new EpisodicWorkingMemory();
        var meta = new MetaLearningAdapter();
        var committee = new MultiAgentCommitteeReasoner();
        var intent = new IntentRecognizer();
        var vectorCache = new LocalVectorSemanticCache();
        var thompson = new ThompsonSamplingLearner();
        var graph = new CodeGraphAnalyzer();
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var causal = new CausalInferenceEngine();
        var miner = new TemporalPatternMiner();

        var pipeline = new UnifiedIntelligencePipeline(
            _roslynAnalyzer, polyglot, dataFlow, anomaly, constraint, attention, bayesian,
            episodic, meta, committee, intent, _tendencyStore, vectorCache, thompson, graph);

        var mcpTools = new CodexMcpTools(
            _tendencyStore, _markovBehavior, _snapshotManager, _config,
            pipeline: pipeline, causalEngine: causal, episodicMemory: episodic,
            committeeReasoner: committee, temporalMiner: miner, cascadeSimulator: cascade);

        var profile = mcpTools.GetTendencyProfile(scope);
        Assert.Contains("prefers_async_await", profile.Keys);
        Assert.DoesNotContain("prefers_verbose_syntax", profile.Keys); // Filtered by Noise Gate (Confidence < 20)

        string predictedFile = mcpTools.PredictNextFile(file1, 0.4);
        Assert.Contains("AuthServiceTests.cs", predictedFile);

        // Test Deep 12-Layer File Analysis via MCP Tool
        var deepReport = mcpTools.AnalyzeFileDeep(file1, file1Code);
        Assert.NotNull(deepReport);
        Assert.Equal(3, deepReport.SecurityFindings.Count);
        Assert.NotNull(deepReport.AttentionContext);
        Assert.NotNull(deepReport.CommitteeDecision);

        // Test Committee Vote via MCP Tool
        var committeeVote = mcpTools.CommitteeVote("Proposal_001", file1Code);
        Assert.NotNull(committeeVote);

        // Test Cascade Refactoring Simulator via MCP Tool
        var cascadeRes = mcpTools.SimulateRefactoringCascade(file1, file1Code, file1Code + "\n// edit");
        Assert.NotNull(cascadeRes);

        // =========================================================================
        // STEP 5: Test MCP Resources & Security Sentinel Push Output
        // =========================================================================
        var mcpResources = new CodexMcpResources(_tendencyStore, _sentinel, _config);
        string tendenciesResource = mcpResources.GetProjectTendencies();
        Assert.Contains("prefers_async_await", tendenciesResource);

        string sentinelResource = mcpResources.GetStrugglingSignals();
        Assert.Contains("AuthService.cs", sentinelResource);
        Assert.Contains("SEC001_HARDCODED_SECRET", sentinelResource);
        Assert.Contains("SEC002_SQL_INJECTION_RISK", sentinelResource);
        Assert.Contains("SEC003_WEAK_CRYPTO", sentinelResource);

        // =========================================================================
        // STEP 6: Test MCP Prompt Ingestion (session_start)
        // =========================================================================
        var mcpPrompts = new CodexMcpPrompts(_snapshotManager, episodic, miner);
        var sessionPrompt = mcpPrompts.GetSessionStartPrompt();
        Assert.NotNull(sessionPrompt);
        Assert.Contains("Session Snapshot", sessionPrompt);
        Assert.Contains("Active Working Memory", sessionPrompt);
    }
}
