using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using ModelContextProtocol.Server;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Regression tests covering deep algorithmic correctness, statistical stability,
/// AST/CFG/semantic parsing integrity, pipeline caching, security guards, and MCP framing.
/// </summary>
public class AlgorithmAndLayerRegressionTests
{
    [Fact]
    public void DeterministicHash_ProducesStableNonNegativeIndicesAndSigns()
    {
        string[] inputs = { "", "AuthService", "async_await", "UserController.CreateAsync", "unicode_اختبار" };
        foreach (var s in inputs)
        {
            ulong h1 = DeterministicHash.Fnv1a64(s, salt: 42U);
            ulong h2 = DeterministicHash.Fnv1a64(s, salt: 42U);
            Assert.Equal(h1, h2);

            int bucket = DeterministicHash.BucketIndex(s, 64, salt: 7U);
            Assert.InRange(bucket, 0, 63);

            double sign = DeterministicHash.SignedUnit(s, salt: 11U);
            Assert.True(sign == 1.0 || sign == -1.0);

            double unit = DeterministicHash.UnitInterval(s, salt: 19U);
            Assert.InRange(unit, 0.0, 1.0);
            Assert.True(unit < 1.0);
        }
    }

    [Fact]
    public void AnomalyDetector_CleanCSharpProducesZeroFalseAnomaliesAndZeroStruggles()
    {
        var sentinel = new DebuggingSentinel();
        var detector = new AnomalyDetector(sentinel);
        string cleanCode = """
            public class Calculator
            {
                public int Add(int a, int b) => a + b;
            }
            """;

        var results = detector.DetectAnomalies(cleanCode);

        Assert.NotEmpty(results);
        Assert.All(results, r => Assert.False(r.IsAnomaly, $"Unexpected anomaly on clean code: {r.Pattern} z={r.ZScore}"));
        Assert.Empty(sentinel.GetStruggles());
    }

    [Fact]
    public void AnomalyDetector_UnsafeAndBlockingCalls_FlagGenuineAnomalies()
    {
        var sentinel = new DebuggingSentinel();
        var detector = new AnomalyDetector(sentinel);
        string riskyCode = """
            public class DangerWorker
            {
                public unsafe void Execute(int* ptr)
                {
                    var task = System.Threading.Tasks.Task.FromResult(1);
                    var val = task.Result;
                    *ptr = val;
                }
            }
            """;

        var results = detector.DetectAnomalies(riskyCode);

        Assert.Contains(results, r => r.Pattern == "unsafe_blocks" && r.IsAnomaly && r.ZScore > 3.0);
        Assert.Contains(results, r => r.Pattern == "prefers_async_await" && r.IsAnomaly && r.ZScore > 3.0);
        Assert.NotEmpty(sentinel.GetStruggles());
    }

    [Fact]
    public void AnomalyDetector_KneserNeyUsesDistinctPredecessorCountsWithoutFloorClamp()
    {
        var detector = new AnomalyDetector();
        for (int i = 0; i < 6; i++)
        {
            detector.RecordNGramTransition($"ctx_{i}", "SharedTarget", 1);
        }
        detector.RecordNGramTransition("anchor", "SharedTarget", 1);
        detector.RecordNGramTransition("anchor", "RareTarget", 1);
        detector.RecordNGramTransition("anchor", "ThirdTarget", 1);
        detector.RecordNGramTransition("anchor", "FourthTarget", 1);

        var pred = detector.PredictNextSemantic("anchor");
        Assert.NotEmpty(pred.Candidates);
        Assert.Equal("SharedTarget", pred.Candidates[0]);
        Assert.True(pred.Confidence > 0.0 && pred.Confidence < 0.60,
            $"Expected unclipped natural Kneser-Ney probability < 0.60 across 4 uniform continuations, got {pred.Confidence}");
    }

    [Fact]
    public void BayesianBeliefRevision_UsesBothMatchAndMismatchLikelihoods()
    {
        var lowFalsePos = new BayesianBeliefRevisionEngine();
        var highFalsePos = new BayesianBeliefRevisionEngine();

        var r1 = lowFalsePos.ReviseBelief("custom_style", matchesObservation: true, likelihoodGivenMatch: 0.90, likelihoodGivenMismatch: 0.05);
        var r2 = highFalsePos.ReviseBelief("custom_style", matchesObservation: true, likelihoodGivenMatch: 0.90, likelihoodGivenMismatch: 0.45);

        Assert.True(r1.PosteriorProbability > r2.PosteriorProbability,
            $"Expected lower false-positive rate (0.05 vs 0.45) to yield higher posterior ({r1.PosteriorProbability} vs {r2.PosteriorProbability})");
    }

    [Fact]
    public void CausalInferenceEngine_IsolatesConfoundersPerEffectDomain()
    {
        var engine = new CausalInferenceEngine();
        engine.RecordObservation("CauseA", "EffectA", "EnvWeb", effectObserved: true);
        engine.RecordObservation("CauseA", "EffectA", "EnvWeb", effectObserved: true);

        for (int i = 0; i < 100; i++)
        {
            engine.RecordObservation("OtherCause", "EffectB", "EnvCli", effectObserved: true);
        }

        var res = engine.EvaluateCausalEffect("causea", "effecta");
        Assert.Equal(1.0, res.CausalDoProbability, precision: 6);
        Assert.True(res.IsTrueCausation);
    }

    [Fact]
    public void ThompsonSamplingLearner_HandlesExtremeAndInvalidShapesSafely()
    {
        var learner = new ThompsonSamplingLearner();
        double sSmall = learner.SampleBeta(1e-5, 1e-5);
        double sNan = learner.SampleBeta(double.NaN, 2.0);
        Assert.InRange(sSmall, 0.0, 1.0);
        Assert.InRange(sNan, 0.0, 1.0);
        Assert.False(double.IsNaN(sSmall));
        Assert.False(double.IsNaN(sNan));
    }

    [Fact]
    public void SelfAttentionEngine_RowsAndWeightsNormalizeAndReflectOrder()
    {
        var engine = new SelfAttentionEngine(8);
        var res1 = engine.ComputeAttention(new[] { "async", "Task", "Fetch", "return" });
        var res2 = engine.ComputeAttention(new[] { "return", "Fetch", "Task", "async" });

        foreach (var row in res1.AttentionMatrix)
        {
            Assert.Equal(1.0, row.Sum(), precision: 6);
        }

        Assert.Equal(1.0, res1.HighlightedContext.Sum(x => x.Weight), precision: 6);
        Assert.NotEqual(res1.AttentionMatrix[0][1], res2.AttentionMatrix[0][1]);
    }

    [Fact]
    public void HyperDimensionalCompressor_ReportsHonestRatioWithoutSyntheticFloor()
    {
        var compressor = new HyperDimensionalCognitiveCompressor();
        var tiny = compressor.CompressCodebaseState(new[] { "a", "b" }, "");

        // rawBytes = 2 => originalBitSize = max(16, 64) = 64 => honest ratio = 0.0%, not fake 96.5%
        Assert.True(tiny.CompressionRatioPercent < 50.0,
            $"Expected honest ratio below 50% on tiny 2-byte symbol set, got {tiny.CompressionRatioPercent}%");
    }

    [Fact]
    public async Task CodeGraphAnalyzer_ThreadSafeSnapshotAndSelfLoopHandling()
    {
        var graph = new CodeGraphAnalyzer();
        graph.AddDependency("SelfNode", "SelfNode");
        graph.AddDependency("Hub", "Leaf1");
        graph.AddDependency("Hub", "Leaf2");
        graph.AddDependency("Hub", "Leaf3");

        var t1 = Task.Run(() =>
        {
            for (int i = 0; i < 100; i++)
                graph.AddDependency($"Caller_{i % 10}", $"Target_{i % 7}");
        });
        var t2 = Task.Run(() =>
        {
            for (int i = 0; i < 40; i++)
            {
                var r = graph.AnalyzeGraph();
                Assert.InRange(r.GraphDensity, 0.0, 1.0);
            }
        });

        await Task.WhenAll(t1, t2);
        var finalRes = graph.AnalyzeGraph();
        Assert.True(finalRes.ImportanceScores["Hub"] >= finalRes.ImportanceScores["Leaf1"]);
    }

    [Fact]
    public void IntelligentFixer_ConvertsPythonConcatToValidFString()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"fixer_{Guid.NewGuid():N}.db");
        try
        {
            using var batcher = new WriteBatcher(new Database(dbPath));
            var store = new TendencyStore(batcher);
            var fixer = new IntelligentFixer(store);
            string py = "def greet(name):\n    msg = \"Hello \" + name + \"!\"\n    return msg\n";

            var proposal = fixer.ProposeFix("greet.py", py, "prefers_fstrings");
            string proposedCode = ((dynamic)proposal.McpContext).proposedCode;

            Assert.Contains("f\"Hello {name}!\"", proposedCode);
            Assert.DoesNotContain("\"Hello f\"", proposedCode);
            Assert.True(proposal.BuildPassed);
        }
        finally
        {
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
        }
    }

    [Fact]
    public void AstToCfg_And_UniversalSemanticEngine_DoNotFalseBranchOrCorruptPythonScopes()
    {
        string pythonCode = """
            def helper():
                pass

            def outer():
                helper()

            outer()
            """;

        var ast = TreeSitterNative.Parse("python", pythonCode);
        var cfg = AstToCfg.Build(ast);

        Assert.DoesNotContain(cfg.Blocks, b => b.Label == "branch_identifier");
        Assert.Single(cfg.Blocks);

        var semantic = UniversalSemanticEngine.Analyze(ast, "app.py", "python");
        Assert.Contains(semantic.CallEdges, c => c.CalleeName == "helper" && c.CallerName == "outer");
        Assert.Contains(semantic.CallEdges, c => c.CalleeName == "outer" && c.CallerName == "global");
    }

    [Fact]
    public void PythonAstParser_DoesNotClassifyEqualityComparisonAsAssignment()
    {
        string py = "if status == 200:\n    ok = True\n";
        var root = PythonAstParser.Parse(py, "check.py");

        Assert.DoesNotContain(root.Children, c => c.Kind == RichAstNodeKind.Assignment && c.Name == "status");
    }

    [Fact]
    public void TreeSitterGrammarRegistry_ResolvesShellAliasWithoutChangingCount53()
    {
        var reg = TreeSitterGrammarRegistry.Instance;
        Assert.Equal(53, reg.GetAllRegisteredGrammars().Count);

        var shellInfo = reg.ResolveByLanguageId("shell");
        Assert.NotNull(shellInfo);
        Assert.Equal("bash", shellInfo!.LanguageId);
    }

    [Fact]
    public void ExpertLanguageAdapter_IgnoresCallsInsideMultilineBlockComments()
    {
        var adapter = new GoExpertAdapter();
        string goCode = """
            package main

            /*
               fakeCommentCall(123)
            */
            func realFn() {
                actualCall()
            }
            """;

        var res = adapter.Analyze("main.go", goCode);
        Assert.NotNull(res.SemanticEnrichment);
        Assert.Contains(res.SemanticEnrichment!.CallEdges, c => c.CalleeName == "actualCall");
        Assert.DoesNotContain(res.SemanticEnrichment!.CallEdges, c => c.CalleeName == "fakeCommentCall");
    }

    [Fact]
    public async Task UnifiedPipeline_CacheHitPreservesCommitteeIntentAndRiskScore()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"pipe_cache_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "cache.db");
        string filePath = Path.Combine(tempDir, "SampleService.cs");

        try
        {
            var config = new CodexConfig { ProjectPath = tempDir };
            var db = new Database(dbPath);
            using var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher, db);
            var roslyn = new RoslynCodeAnalyzer();
            var dataFlow = new DataFlowAnalyzer();

            var pipeline = new UnifiedIntelligencePipeline(
                roslyn,
                new TreeSitterPolyglotAnalyzer(roslyn),
                dataFlow,
                new AnomalyDetector(),
                new SymbolicConstraintVerifier(),
                new SelfAttentionEngine(),
                new BayesianBeliefRevisionEngine(batcher, db),
                new EpisodicWorkingMemory(32, batcher, db),
                new MetaLearningAdapter(),
                new MultiAgentCommitteeReasoner(roslyn, dataFlow),
                new IntentRecognizer(),
                store,
                new LocalVectorSemanticCache(),
                new ThompsonSamplingLearner(),
                new CodeGraphAnalyzer(),
                batcher,
                tempDir,
                db);

            string code = "public class SampleService { public int Compute(int x) => x * 2; }";
            var first = pipeline.ProcessFile(filePath, code, "dev");
            await batcher.FlushAsync();

            var second = pipeline.ProcessFile(filePath, code, "dev");
            Assert.Equal(first.ProcessedAt, second.ProcessedAt);
            Assert.NotNull(second.CommitteeDecision);
            Assert.NotNull(second.DataFlowImpact);
            Assert.NotNull(second.Intent);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DebuggingSentinel_RepeatedReopenWorksAcrossFull180SecondWindow()
    {
        var sentinel = new DebuggingSentinel();
        var t0 = DateTime.UtcNow.AddMinutes(-5);

        // 4 accesses separated by 35s span (0s, 35s, 70s, 105s) — older than 60s RFS window but inside 180s reopen window
        sentinel.RecordFileAccess("Target.cs", t0);
        sentinel.RecordFileAccess("Target.cs", t0.AddSeconds(35));
        sentinel.RecordFileAccess("Target.cs", t0.AddSeconds(70));
        sentinel.RecordFileAccess("Target.cs", t0.AddSeconds(105));

        Assert.Contains(sentinel.GetStruggles(t0.AddSeconds(105)),
            s => s.Reason.Equals("RepeatedReopen", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void IgnoreFilter_DoesNotIgnoreFilesDueToAncestorBuildFolder()
    {
        string tempParent = Path.Combine(Path.GetTempPath(), $"ancestor_test_{Guid.NewGuid():N}", "build", "repo");
        Directory.CreateDirectory(tempParent);
        try
        {
            var filter = new IgnoreFilter(tempParent);
            Assert.False(filter.ShouldIgnore(Path.Combine(tempParent, "src", "App.cs")));
            Assert.True(filter.ShouldIgnore(Path.Combine(tempParent, "bin", "Debug", "App.dll")));
        }
        finally
        {
            string top = Directory.GetParent(Directory.GetParent(tempParent)!.FullName)!.FullName;
            try { Directory.Delete(top, recursive: true); } catch { }
        }
    }

    [Fact]
    public void CodexMcpTools_RegistersAll34AssemblyToolsBlocksTraversalAndIndexesSymbols()
    {
        var toolMethods = typeof(CodexMcpTools)
            .GetMethods()
            .Select(m => (Method: m, Attr: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(x => x.Attr != null)
            .ToList();

        Assert.Equal(33, toolMethods.Count);

        var assemblyToolMethods = typeof(CodexMcpTools).Assembly
            .GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() != null)
            .ToList();

        Assert.Equal(34, assemblyToolMethods.Count);

        foreach (var method in assemblyToolMethods)
        {
            foreach (var p in method.GetParameters())
            {
                if (p.ParameterType == typeof(System.Threading.CancellationToken) ||
                    p.ParameterType.Namespace?.StartsWith("ModelContextProtocol", StringComparison.Ordinal) == true)
                {
                    continue;
                }

                Assert.True(p.GetCustomAttributes(typeof(DescriptionAttribute), false).Any(),
                    $"Parameter '{p.Name}' on tool '{method.Name}' is missing [Description].");
            }
        }

        string tempRoot = Path.Combine(Path.GetTempPath(), $"bennu_mcp_tools_{Guid.NewGuid():N}");
        string projectDir = Path.Combine(tempRoot, "proj");
        string siblingEvilDir = Path.Combine(tempRoot, "proj_evil");
        Directory.CreateDirectory(projectDir);
        Directory.CreateDirectory(siblingEvilDir);

        string csFile = Path.Combine(projectDir, "AlphaService.cs");
        string pyFile = Path.Combine(projectDir, "helper.py");
        string evilFile = Path.Combine(siblingEvilDir, "Secret.cs");
        File.WriteAllText(csFile, "public class AlphaService { public int Run() => 42; }");
        File.WriteAllText(pyFile, "def compute_val(x):\n    return x + 1\n");
        File.WriteAllText(evilFile, "public class Secret { }");

        try
        {
            var db = new Database(Path.Combine(projectDir, "bennu.db"));
            using var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher, db);
            var markov = new MarkovBehavior(batcher, db);
            var sentinel = new DebuggingSentinel(new CodexConfig { ProjectPath = projectDir });
            var config = new CodexConfig { ProjectPath = projectDir };
            var snapshot = new SnapshotManager(config, store, sentinel);
            var tools = new CodexMcpTools(store, markov, snapshot, config);

            // Sibling-prefix traversal must throw across AnalyzeFileDeep, ApplyFix, and Summarize
            Assert.Throws<ArgumentException>(() => tools.AnalyzeFileDeep(evilFile));
            Assert.Throws<ArgumentException>(() => tools.ApplyFix(evilFile, "prefers_record_types"));
            Assert.Throws<ArgumentException>(() => tools.Summarize(evilFile));

            // Relative traversal outside project root must also throw
            Assert.Throws<ArgumentException>(() => tools.Summarize("../proj_evil/Secret.cs"));

            string reindexResult = tools.ReindexSymbols(projectDir);
            Assert.Contains("Scanned 2 file(s)", reindexResult);
            Assert.True(ProjectSymbolIndex.Count > 0, $"Expected indexed symbols > 0, got response: {reindexResult}");
        }
        finally
        {
            ProjectSymbolIndex.Clear();
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task McpStdioHeaderTransport_AutoMatchesClientNdjsonAndContentLengthFraming()
    {
        // 1. NDJSON input -> NDJSON output (no Content-Length header injected)
        var stateNdjson = new McpStdioHeaderTransport.FramingState();
        byte[] ndjsonBytes = Encoding.UTF8.GetBytes("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}\n");
        using var inNdjson = new McpStdioHeaderTransport.HeaderFramedInputStream(new MemoryStream(ndjsonBytes), stateNdjson);
        using var outNdjsonUnderlying = new MemoryStream();
        using var outNdjson = new McpStdioHeaderTransport.HeaderFramedOutputStream(outNdjsonUnderlying, stateNdjson);

        byte[] buf = new byte[512];
        int nRead = await inNdjson.ReadAsync(buf, 0, buf.Length);
        Assert.True(nRead > 0);
        Assert.False(stateNdjson.UseContentLength);

        byte[] reply = Encoding.UTF8.GetBytes("{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}\n");
        await outNdjson.WriteAsync(reply, 0, reply.Length);
        await outNdjson.FlushAsync();
        string writtenNdjson = Encoding.UTF8.GetString(outNdjsonUnderlying.ToArray());
        Assert.DoesNotContain("Content-Length:", writtenNdjson);
        Assert.StartsWith("{\"jsonrpc\":\"2.0\"", writtenNdjson);

        // 2. Content-Length input -> Content-Length output
        var stateCl = new McpStdioHeaderTransport.FramingState();
        string msg = "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"ping\"}";
        byte[] clBytes = Encoding.UTF8.GetBytes($"Content-Length: {Encoding.UTF8.GetByteCount(msg)}\r\n\r\n{msg}");
        using var inCl = new McpStdioHeaderTransport.HeaderFramedInputStream(new MemoryStream(clBytes), stateCl);
        using var outClUnderlying = new MemoryStream();
        using var outCl = new McpStdioHeaderTransport.HeaderFramedOutputStream(outClUnderlying, stateCl);

        int clRead = await inCl.ReadAsync(buf, 0, buf.Length);
        Assert.True(clRead > 0);
        Assert.True(stateCl.UseContentLength);

        await outCl.WriteAsync(reply, 0, reply.Length);
        await outCl.FlushAsync();
        string writtenCl = Encoding.UTF8.GetString(outClUnderlying.ToArray());
        Assert.StartsWith("Content-Length:", writtenCl);
    }
}
