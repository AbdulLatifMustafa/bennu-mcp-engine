using System;
using System.IO;
using System.Linq;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodexEngine.Tests;

public class IntelligentAssistantRegressionTests
{
    [Fact]
    public void CommitteeVote_DetectsPythonSqlConcatAndCredentialPrefix_AndAppliesSecurityVeto()
    {
        string fakeToken = "ghp_" + "SampleSecretTokenValue123456789";
        string pythonCode = $$"""
            def find_user(cursor, user_id: str):
                query = "SELECT id, email FROM users WHERE id = '" + user_id + "'"
                cursor.execute(query)
                return cursor.fetchall()

            def load_debug_secret():
                token = "{{fakeToken}}"
                return token
            """;

        var committee = new MultiAgentCommitteeReasoner();
        var result = committee.EvaluateProposal("audit-py", pythonCode, "auth_service.py");

        Assert.False(result.FinalApproved);
        Assert.True(result.WeightedApprovalScore <= 0.35);
        var secVote = Assert.Single(result.AgentVotes, v => v.AgentName == "SecurityAgent");
        Assert.False(secVote.ApproveProposal);
        Assert.Contains("SEC002_SQL_INJECTION", secVote.Rationale);
        Assert.Contains("SEC001_HARDCODED_SECRET", secVote.Rationale);
        Assert.Contains("Security Veto Triggered: True", result.ConsensusSummary);

        // Clean refactored code reading from os.environ and parameterized SQL must be approved without false positives
        string cleanPythonCode = """
            import os

            def find_user(cursor, user_id: str) -> list:
                cursor.execute("SELECT id, email FROM users WHERE id = ?", (user_id,))
                return cursor.fetchall()

            def load_debug_secret() -> str:
                return os.environ["API_TOKEN"]
            """;

        var cleanResult = committee.EvaluateProposal("audit-py-clean", cleanPythonCode, "auth_service.py");
        Assert.True(cleanResult.FinalApproved, cleanResult.ConsensusSummary);
        Assert.Contains("Next Actions: Clean to proceed.", cleanResult.ConsensusSummary);
    }

    [Fact]
    public void DataFlowAndTreeSitter_TagFindingsWithActualLanguageAndExactLines()
    {
        string pythonCode = """
            def greet(name: str) -> str:
                return "Hello " + name

            def find_user(cursor, user_id: str):
                query = "SELECT id FROM users WHERE id = '" + user_id + "'"
                cursor.execute(query)
                return cursor.fetchall()
            """;

        var dfa = new DataFlowAnalyzer();
        var taint = dfa.TrackTaint(pythonCode, "python");
        Assert.NotEmpty(taint.SecurityFindings);
        Assert.All(taint.SecurityFindings, f => Assert.Equal("python", f.Language));

        var ts = new TreeSitterEngine();
        var tsResult = ts.Analyze("python", pythonCode, "auth_service.py");
        var sqlFindings = tsResult.SecurityFindings.Where(f => f.RuleId == "SEC002_SQL_INJECTION").ToList();
        Assert.NotEmpty(sqlFindings);
        Assert.All(sqlFindings, f =>
        {
            Assert.Equal("python", f.Language);
            Assert.True(f.LineNumber >= 5, $"Expected SQL finding on line >= 5, got {f.LineNumber}");
        });
    }

    [Fact]
    public void CSharpLanguageAdapter_PopulatesRoslynSemanticEnrichmentForIndexing()
    {
        var adapter = new CSharpLanguageAdapter(new CSharpSemanticBackend());
        string code = """
            using System;
            namespace Demo;
            public class InvoiceEngine
            {
                public decimal Calculate(decimal price) => price * 1.14m;
            }
            """;

        var res = adapter.Analyze("InvoiceEngine.cs", code);
        Assert.Equal("REAL_COMPILER_ANALYSIS", res.AnalysisMode);
        Assert.NotNull(res.SemanticEnrichment);
        Assert.True(res.SemanticEnrichment!.TotalNamedSymbols >= 2);
        Assert.Contains(res.SemanticEnrichment.Declarations, d => d.Name == "InvoiceEngine");
        Assert.Contains(res.SemanticEnrichment.Declarations, d => d.Name == "Calculate");
    }

    [Fact]
    public void RememberExplicitDirective_ImmediatelyConfirmsAndSurfacesInRecall()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bennu_remember_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            var config = new CodexConfig { ProjectPath = tempDir };
            var db = new Database(config);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher, db);
            var markov = new MarkovBehavior(batcher);
            var sentinel = new DebuggingSentinel(config);
            var snapshot = new SnapshotManager(config, store, sentinel);
            var tools = new CodexMcpTools(store, markov, snapshot, config);

            // Passive single observation remains below >=20 noise gate, yet recall surfaces transparent tentative hint
            string passiveMsg = tools.Remember("passive_pref", true, "test_scope", explicitDirective: false);
            Assert.Contains("tentative", passiveMsg, StringComparison.OrdinalIgnoreCase);
            string passiveRecall = tools.Recall("passive_pref", "test_scope");
            Assert.Contains("Tentative memory", passiveRecall);

            // Explicit assistant directive graduates immediately to confirmed active rule
            string explicitMsg = tools.Remember("prefers_parameterized_sql", true, "test_scope", explicitDirective: true);
            Assert.Contains("CONFIRMED", explicitMsg);
            string explicitRecall = tools.Recall("prefers_parameterized_sql", "test_scope");
            Assert.Contains("Active rule", explicitRecall);
            Assert.True(store.GetTendencyProfile("test_scope").ContainsKey("prefers_parameterized_sql"));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task PipelineHealthCheck_AndDetailLevels_StayLosslessAcrossWarmSqliteCache()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bennu_cache_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            string sampleFile = Path.Combine(tempDir, "OrderService.cs");
            string sampleCode = """
                using System;
                using System.Collections.Generic;
                namespace Shop;
                public class OrderService
                {
                    public decimal Sum(IReadOnlyList<decimal> prices)
                    {
                        decimal total = 0m;
                        foreach (var p in prices) total += p;
                        return total;
                    }
                }
                """;
            File.WriteAllText(sampleFile, sampleCode);

            var config = new CodexConfig { ProjectPath = tempDir };
            var db = new Database(config);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher, db);
            var markov = new MarkovBehavior(batcher);
            var sentinel = new DebuggingSentinel(config);
            var snapshot = new SnapshotManager(config, store, sentinel);
            var pipeline = new UnifiedIntelligencePipeline(
                new RoslynCodeAnalyzer(),
                new TreeSitterPolyglotAnalyzer(),
                new DataFlowAnalyzer(),
                new AnomalyDetector(),
                new SymbolicConstraintVerifier(),
                new SelfAttentionEngine(),
                new BayesianBeliefRevisionEngine(),
                new EpisodicWorkingMemory(),
                new MetaLearningAdapter(),
                new MultiAgentCommitteeReasoner(),
                new IntentRecognizer(),
                store,
                new LocalVectorSemanticCache(),
                new ThompsonSamplingLearner(),
                new CodeGraphAnalyzer(),
                database: db,
                writeBatcher: batcher,
                projectPath: tempDir);

            // Execute once and flush queued SQLite write so second call hits persistent SQLite cache
            var cold = pipeline.ProcessFile(sampleFile, sampleCode, "test_scope");
            await batcher.FlushAsync();

            var warm = pipeline.ProcessFile(sampleFile, sampleCode, "test_scope");
            Assert.NotNull(cold.ConstraintCheck);
            Assert.NotNull(warm.ConstraintCheck);
            Assert.NotNull(warm.CommitteeDecision);
            Assert.Equal(cold.SemanticEnrichment?.TotalNamedSymbols, warm.SemanticEnrichment?.TotalNamedSymbols);

            // Verify detailLevel projections + ReasonOverCodeChanges on Python candidates
            var tools = new CodexMcpTools(store, markov, snapshot, config, pipeline: pipeline);
            var fullProj = tools.AnalyzeFileDeep("OrderService.cs", detailLevel: "full");
            var compactProj = tools.AnalyzeFileDeep("OrderService.cs", detailLevel: "compact");
            Assert.NotEmpty(fullProj.SemanticEnrichment!.Declarations);
            Assert.Empty(compactProj.SemanticEnrichment!.Declarations);

            string insecurePy = "def q(cur, uid):\n    s = \"SELECT * FROM u WHERE id='\" + uid + \"'\"\n    cur.execute(s)";
            string safePy = "def q(cur, uid: str) -> list:\n    cur.execute(\"SELECT * FROM u WHERE id = ?\", (uid,))\n    return cur.fetchall()";
            var reasoning = tools.ReasonOverCodeChanges("auth.py", insecurePy, new[] { insecurePy, safePy });
            Assert.Equal("Candidate_2", reasoning.SelectedHypothesisId);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task McpSelfVerification_PassesRepeatedRunsIncludingPipelineLiveExecution()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bennu_health_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            var services = new ServiceCollection();
            var config = new CodexConfig { ProjectPath = tempDir };
            services.AddSingleton(config);
            services.AddSingleton<Database>();
            services.AddSingleton<WriteBatcher>();
            services.AddSingleton<ServerContext>();
            services.AddSingleton<TendencyStore>();
            services.AddSingleton<MarkovBehavior>();
            services.AddSingleton<DebuggingSentinel>();
            services.AddSingleton<SnapshotManager>();
            services.AddSingleton<EngineeringCognitiveCore>();
            services.AddSingleton<CodeGraphAnalyzer>();
            services.AddSingleton<RoslynCodeAnalyzer>();
            services.AddSingleton<TreeSitterPolyglotAnalyzer>();
            services.AddSingleton<DataFlowAnalyzer>();
            services.AddSingleton<AnomalyDetector>();
            services.AddSingleton<SymbolicConstraintVerifier>();
            services.AddSingleton<SelfAttentionEngine>();
            services.AddSingleton<BayesianBeliefRevisionEngine>();
            services.AddSingleton<EpisodicWorkingMemory>();
            services.AddSingleton<TemporalPatternMiner>();
            services.AddSingleton<MetaLearningAdapter>();
            services.AddSingleton<MultiAgentCommitteeReasoner>();
            services.AddSingleton<HierarchicalTaskPlanner>();
            services.AddSingleton<IntentRecognizer>();
            services.AddSingleton<ThompsonSamplingLearner>();
            services.AddSingleton<LocalVectorSemanticCache>();
            services.AddSingleton<RealityCorrelationEngine>();
            services.AddSingleton<IntelligentFixer>();
            services.AddSingleton<UnifiedIntelligencePipeline>();
            services.AddSingleton<CodexMcpResources>();

            using var sp = services.BuildServiceProvider();
            var batcher = sp.GetRequiredService<WriteBatcher>();
            var verifier = new McpSelfVerificationEngine(sp);

            var firstRun = verifier.RunDiagnosticSweep();
            await batcher.FlushAsync();
            var secondRun = verifier.RunDiagnosticSweep();

            Assert.True(firstRun.AllHealthy);
            Assert.True(secondRun.AllHealthy);
            Assert.Contains(secondRun.Diagnostics, d => d.ComponentName == "Pipeline Live Execution" && d.IsHealthy);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}
