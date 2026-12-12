using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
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

public class CodeQualityMcpTests
{
    private readonly ITestOutputHelper _output;

    public CodeQualityMcpTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TestCurrentMcpCodeQualityAndSecurity()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("MCP CODE QUALITY AND SECURITY AUDIT");
        _output.WriteLine("======================================================================");

        // 1. Locate the source directories
        string baseDir = AppContext.BaseDirectory;
        string? projectRoot = null;
        string? current = baseDir;

        while (current != null)
        {
            if (Directory.Exists(Path.Combine(current, "src", "CodexEngine", "Mcp")))
            {
                projectRoot = current;
                break;
            }
            current = Path.GetDirectoryName(current);
        }

        Assert.NotNull(projectRoot);
        string mcpSourceDir = Path.Combine(projectRoot, "src", "CodexEngine", "Mcp");
        _output.WriteLine($"Project Root: {projectRoot}");
        _output.WriteLine($"Target MCP Source Folder: {mcpSourceDir}");

        Assert.True(Directory.Exists(mcpSourceDir), $"MCP Source directory does not exist at: {mcpSourceDir}");

        var sourceFiles = Directory.GetFiles(mcpSourceDir, "*.cs");
        _output.WriteLine($"Found {sourceFiles.Length} C# source files to analyze.");
        Assert.NotEmpty(sourceFiles);

        // 2. Initialize the Codex MCP Tools and Pipeline
        string tempDir = Path.Combine(Path.GetTempPath(), $"mcp_quality_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_mcp_quality.db");

        var config = new CodexConfig { ProjectPath = projectRoot };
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
            episodic, meta, committee, intent, store, vectorCache, thompson, graph, batcher, projectRoot);

        var mcpTools = new CodexMcpTools(
            store, markov, snapshotMgr, config,
            pipeline: pipeline, causalEngine: causal, episodicMemory: episodic,
            committeeReasoner: committee, temporalMiner: miner, cascadeSimulator: cascade);

        int criticalSecurityIssuesCount = 0;
        int filesAnalyzed = 0;

        try
        {
            foreach (var file in sourceFiles)
            {
                string filename = Path.GetFileName(file);
                string content = File.ReadAllText(file);

                _output.WriteLine($"\nAnalyzing file: {filename} ({content.Length} characters)...");

                // Run 12-layer pipeline through MCP tools
                var report = mcpTools.AnalyzeFileDeep(file, content);

                _output.WriteLine($"  - Style Patterns: {string.Join(", ", report.DetectedStylePatterns)}");
                _output.WriteLine($"  - Intent Recognized: '{report.Intent?.PrimaryIntent}' (Conf: {report.Intent?.Confidence:P0})");
                _output.WriteLine($"  - Data Flow Risk Score: {report.DataFlowImpact?.RiskScore:F2}");

                if (report.CommitteeDecision != null)
                {
                    _output.WriteLine($"  - Committee Decision: {(report.CommitteeDecision.FinalApproved ? "APPROVED" : "REJECTED")} (Score: {report.CommitteeDecision.WeightedApprovalScore:P0})");
                    foreach (var vote in report.CommitteeDecision.AgentVotes)
                    {
                        _output.WriteLine($"    * [{vote.AgentName}] Verdict: {(vote.ApproveProposal ? "APPROVE" : "REJECT")} | Score: {vote.Score:P0} | Rationale: {vote.Rationale}");
                    }
                }

                if (report.SecurityFindings.Count > 0)
                {
                    _output.WriteLine("  ⚠️ Security Findings:");
                    foreach (var finding in report.SecurityFindings)
                    {
                        _output.WriteLine($"    * Line {finding.LineNumber}: [{finding.Severity}] {finding.RuleId} - {finding.Description}");
                        if (finding.Severity == "CRITICAL" || finding.Severity == "HIGH")
                        {
                            criticalSecurityIssuesCount++;
                        }
                    }
                }
                else
                {
                    _output.WriteLine("  ✓ No security findings detected.");
                }

                filesAnalyzed++;
            }

            _output.WriteLine("\n======================================================================");
            _output.WriteLine("AUDIT RESULTS SUMMARY");
            _output.WriteLine($"Files Analyzed: {filesAnalyzed}");
            _output.WriteLine($"Critical/High Security Findings: {criticalSecurityIssuesCount}");
            _output.WriteLine("======================================================================");

            Assert.Equal(0, criticalSecurityIssuesCount);
        }
        finally
        {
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
}
