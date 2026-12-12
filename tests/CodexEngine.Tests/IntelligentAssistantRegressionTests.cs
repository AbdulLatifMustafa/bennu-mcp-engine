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

    [Fact]
    public void CommitteeVote_AppliesQuorumVetoWhenPerformanceAndReadabilityFailSimultaneously()
    {
        string blockingSpaghetti = """
            using System.Threading;
            public class LegacySyncWorker
            {
                public int RunSlow(int x)
                {
                    Thread.Sleep(500);
                    if (x > 0) { if (x > 1) { if (x > 2) { if (x > 3) { if (x > 4) { if (x > 5) return x; } } } } }
                    return 0;
                }
            }
            """;

        var committee = new MultiAgentCommitteeReasoner();
        var res = committee.EvaluateProposal("adv-blocking", blockingSpaghetti, "LegacySyncWorker.cs");

        Assert.False(res.FinalApproved);
        Assert.True(res.WeightedApprovalScore <= 0.45);
        Assert.Contains("Consensus Quorum Veto: True", res.ConsensusSummary);
    }

    [Fact]
    public void ReasonOverCodeChanges_PrefersCandidateCoveringMoreConfirmedDeveloperRules()
    {
        string bad = "public class ItemDto { public string Id { get; set; } public int Run(int x) { System.Threading.Thread.Sleep(10); return eval(x); } }";
        string mid = "public class ItemDto { public async System.Threading.Tasks.Task<int> RunAsync(int x) { await System.Threading.Tasks.Task.Yield(); return x; } }";
        string best = "public record ItemDto(string Id) { public async System.Threading.Tasks.Task<int> RunAsync(int x) { await System.Threading.Tasks.Task.Yield(); return x; } }";

        var engine = new CognitiveReasoningEngine();
        var profile = new Dictionary<string, double>
        {
            ["prefers_record_types"] = 0.95,
            ["prefers_async_await"] = 0.95
        };

        var res = engine.ReasonOverHypotheses("ItemDto.cs", new[]
        {
            ("Candidate_1", "Blocking", bad, (IReadOnlyList<string>)new[] { "class" }),
            ("Candidate_2", "Async class", mid, (IReadOnlyList<string>)new[] { "prefers_async_await" }),
            ("Candidate_3", "Record + async", best, (IReadOnlyList<string>)new[] { "prefers_record_types", "prefers_async_await" })
        }, profile);

        Assert.Equal("Candidate_3", res.SelectedHypothesisId);
        var c2 = Assert.Single(res.Hypotheses, h => h.HypothesisId == "Candidate_2");
        var c3 = Assert.Single(res.Hypotheses, h => h.HypothesisId == "Candidate_3");
        Assert.True(c3.QScore > c2.QScore, $"Expected Candidate_3 ({c3.QScore:F3}) > Candidate_2 ({c2.QScore:F3})");
    }

    [Fact]
    public void MarkovAndEpisodic_ResolveByBasenameAcrossMcpFileNavigations()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bennu_nav_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            string f1 = Path.Combine(tempDir, "OrderController.cs");
            string f2 = Path.Combine(tempDir, "OrderService.cs");
            File.WriteAllText(f1, "public class OrderController { }");
            File.WriteAllText(f2, "public class OrderService { }");

            var config = new CodexConfig { ProjectPath = tempDir };
            var db = new Database(config);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher, db);
            var markov = new MarkovBehavior(batcher, db);
            var sentinel = new DebuggingSentinel(config);
            var snapshot = new SnapshotManager(config, store, sentinel);
            var episodic = new EpisodicWorkingMemory(32, batcher, db);
            var pipeline = new UnifiedIntelligencePipeline(
                new RoslynCodeAnalyzer(), new TreeSitterPolyglotAnalyzer(), new DataFlowAnalyzer(),
                new AnomalyDetector(), new SymbolicConstraintVerifier(), new SelfAttentionEngine(),
                new BayesianBeliefRevisionEngine(), episodic, new MetaLearningAdapter(),
                new MultiAgentCommitteeReasoner(), new IntentRecognizer(), store,
                new LocalVectorSemanticCache(), new ThompsonSamplingLearner(), new CodeGraphAnalyzer(),
                database: db, writeBatcher: batcher, projectPath: tempDir);
            var tools = new CodexMcpTools(store, markov, snapshot, config, pipeline: pipeline, episodicMemory: episodic);

            tools.AnalyzeFileDeep("OrderController.cs", detailLevel: "compact");
            tools.AnalyzeFileDeep("OrderService.cs", detailLevel: "compact");

            string pred = tools.PredictNextFile("OrderController.cs", 0.5);
            Assert.Contains("OrderService.cs", pred);

            var recalled = tools.GetEpisodicMemory("OrderService");
            Assert.NotEmpty(recalled);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void CascadeRefactoring_FailsDryRunBuildWhenRemovedSymbolBreaksDependentFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bennu_cascade_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            string svcPath = Path.Combine(tempDir, "OrderService.cs");
            string ctrlPath = Path.Combine(tempDir, "OrderController.cs");
            string orig = "public class OrderService { public int ComputeTotal(int x) => x; }";
            string renamed = "public class OrderService { public int ComputeGrandTotal(int x) => x; }";
            string ctrl = "public class OrderController { public int Run() => new OrderService().ComputeTotal(5); }";

            File.WriteAllText(svcPath, orig);
            File.WriteAllText(ctrlPath, ctrl);

            var sim = new CascadeRefactoringSimulator();
            var res = sim.SimulateRefactoring(svcPath, orig, renamed, new[] { ctrlPath });

            Assert.False(res.DryRunBuildPassed);
            Assert.True(res.TotalBrokenReferences >= 1);
            Assert.Contains(ctrlPath, res.AffectedDependentFiles);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void TraceCrossLanguageBoundary_AndRoslynRecordFixer_HandleRealContracts()
    {
        var analyzer = new CrossLanguageAnalyzer();
        string fe = """{"name":"OrderPayload","fields":["customerId","totalAmount","couponCode"]}""";
        string be = """{"name":"OrderRequest","fields":["customerId","totalAmount"]}""";
        var links = analyzer.TraceContractJson(fe, be);

        Assert.Equal(3, links.Count);
        Assert.Contains(links, l => l.BoundaryType == "CONTRACT_FIELD_MATCH" && l.SourceSymbolOrEndpoint == "customerId");
        Assert.Contains(links, l => l.BoundaryType == "CONTRACT_DRIFT_MISSING_ON_BACKEND" && l.SourceSymbolOrEndpoint == "couponCode");

        var fixer = new IntelligentFixer();
        var proposal = fixer.ProposeFix("OrderDto.cs", "public class OrderDto { public string Id { get; init; } }", "prefers_record_types");
        Assert.True(proposal.BuildPassed);
        Assert.Contains("public record OrderDto", proposal.Diff);
    }
}
