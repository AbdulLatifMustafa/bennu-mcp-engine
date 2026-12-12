using System;
using System.IO;
using System.Linq;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Proves that CodexEngine successfully parses, analyzes, and signs evidence chains
/// across all 5 supported programming languages: C#, Python, Go, TypeScript/JavaScript, and Rust.
/// </summary>
public class AllPolyglotLanguagesRealityTests : IDisposable
{
    private readonly string _tempDir;
    private readonly ServiceProvider _serviceProvider;
    private readonly UnifiedIntelligencePipeline _pipeline;
    private readonly EngineeringCognitiveCore _cognitiveCore;
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public AllPolyglotLanguagesRealityTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
        _tempDir = Path.Combine(Path.GetTempPath(), $"polyglot_all_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        var services = new ServiceCollection();

        var config = new CodexConfig { ProjectPath = _tempDir };
        services.AddSingleton(config);
        services.AddSingleton<AdaptiveErrorBudget>();
        services.AddSingleton<Database>(sp => new Database(config));
        services.AddSingleton<WriteBatcher>();

        services.AddSingleton<RoslynCodeAnalyzer>();
        services.AddSingleton<TreeSitterPolyglotAnalyzer>();
        services.AddSingleton<DataFlowAnalyzer>();
        services.AddSingleton<AnomalyDetector>();
        services.AddSingleton<SymbolicConstraintVerifier>();
        services.AddSingleton<SelfAttentionEngine>();
        services.AddSingleton<BayesianBeliefRevisionEngine>(sp => new BayesianBeliefRevisionEngine(sp.GetRequiredService<WriteBatcher>(), sp.GetRequiredService<Database>()));
        services.AddSingleton<EpisodicWorkingMemory>(sp => new EpisodicWorkingMemory(10, sp.GetRequiredService<WriteBatcher>(), sp.GetRequiredService<Database>()));
        services.AddSingleton<MetaLearningAdapter>();
        services.AddSingleton<MultiAgentCommitteeReasoner>();
        services.AddSingleton<IntentRecognizer>();
        services.AddSingleton<TendencyStore>(sp => new TendencyStore(sp.GetRequiredService<WriteBatcher>()));
        services.AddSingleton<LocalVectorSemanticCache>();
        services.AddSingleton<ThompsonSamplingLearner>();
        services.AddSingleton<CodeGraphAnalyzer>();

        services.AddSingleton<CausalInferenceEngine>(sp => new CausalInferenceEngine(sp.GetRequiredService<WriteBatcher>()));
        services.AddSingleton<TemporalPatternMiner>(sp => new TemporalPatternMiner(sp.GetRequiredService<WriteBatcher>()));
        services.AddSingleton<HierarchicalTaskPlanner>();
        services.AddSingleton<CognitiveBlackboard>(sp => new CognitiveBlackboard(sp.GetRequiredService<WriteBatcher>()));
        services.AddSingleton<ActionExecutionEngine>();
        services.AddSingleton<GoalPlanManager>();
        services.AddSingleton<EngineeringCognitiveCore>();
        services.AddSingleton<RealityCorrelationEngine>();
        services.AddSingleton<PerformanceVerifier>();

        services.AddSingleton<UnifiedIntelligencePipeline>(sp => new UnifiedIntelligencePipeline(
            roslynAnalyzer: sp.GetRequiredService<RoslynCodeAnalyzer>(),
            polyglotAnalyzer: sp.GetRequiredService<TreeSitterPolyglotAnalyzer>(),
            dataFlowAnalyzer: sp.GetRequiredService<DataFlowAnalyzer>(),
            anomalyDetector: sp.GetRequiredService<AnomalyDetector>(),
            constraintVerifier: sp.GetRequiredService<SymbolicConstraintVerifier>(),
            attentionEngine: sp.GetRequiredService<SelfAttentionEngine>(),
            bayesianEngine: sp.GetRequiredService<BayesianBeliefRevisionEngine>(),
            episodicMemory: sp.GetRequiredService<EpisodicWorkingMemory>(),
            metaLearner: sp.GetRequiredService<MetaLearningAdapter>(),
            committee: sp.GetRequiredService<MultiAgentCommitteeReasoner>(),
            intentRecognizer: sp.GetRequiredService<IntentRecognizer>(),
            tendencyStore: sp.GetRequiredService<TendencyStore>(),
            vectorCache: sp.GetRequiredService<LocalVectorSemanticCache>(),
            thompsonSampler: sp.GetRequiredService<ThompsonSamplingLearner>(),
            codeGraph: sp.GetRequiredService<CodeGraphAnalyzer>(),
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            projectPath: _tempDir,
            causalEngine: sp.GetRequiredService<CausalInferenceEngine>(),
            temporalMiner: sp.GetRequiredService<TemporalPatternMiner>(),
            taskPlanner: sp.GetRequiredService<HierarchicalTaskPlanner>(),
            blackboard: sp.GetRequiredService<CognitiveBlackboard>(),
            planManager: sp.GetRequiredService<GoalPlanManager>(),
            cognitiveCore: sp.GetRequiredService<EngineeringCognitiveCore>(),
            performanceVerifier: sp.GetRequiredService<PerformanceVerifier>()
        ));

        _serviceProvider = services.BuildServiceProvider();
        _pipeline = _serviceProvider.GetRequiredService<UnifiedIntelligencePipeline>();
        _cognitiveCore = _serviceProvider.GetRequiredService<EngineeringCognitiveCore>();
    }

    [Theory]
    [InlineData("csharp", "helper.cs", "public class Processor { public void Run() { ExecuteJob(); } }")]
    [InlineData("python", "analytics.py", "def analyze():\n    extract_metrics()\n")]
    [InlineData("go", "server.go", "package main\nfunc main() {\n    StartListening()\n}\n")]
    [InlineData("javascript", "app.js", "function init() {\n    loadConfig();\n}\n")]
    [InlineData("rust", "lib.rs", "fn run_pipeline() {\n    verify_cache();\n}\n")]
    public void Pipeline_ProcessesAllLanguagesSuccessfully(string languageId, string filename, string code)
    {
        // Arrange
        string filePath = Path.Combine(_tempDir, filename);
        File.WriteAllText(filePath, code);

        // Act
        var report = _pipeline.ProcessFile(filePath, code, "dev_scope");

        // Assert
        Assert.NotNull(report);
        Assert.Equal(filePath, report.FilePath);
        Assert.NotNull(report.CognitiveVerdict);
        
        // Assert cryptographic provenance chain is generated and integral
        var chain = report.CognitiveVerdict.ProvenanceChain;
        Assert.NotNull(chain);
        Assert.True(chain.VerifyIntegrity(), $"Provenance chain failed signature validation for language {languageId}");
    }

    [Fact]
    public void Diagnostic_PrintMcpPayloadForEachLanguage()
    {
        var registry = TreeSitterGrammarRegistry.Instance;
        var grammars = registry.GetAllRegisteredGrammars();

        _output.WriteLine($"=== MCP POLYGLOT DIAGNOSTICS REPORT FOR {grammars.Count} LANGUAGES ===");
        var sw = System.Diagnostics.Stopwatch.StartNew();

        int successCount = 0;
        foreach (var grammar in grammars)
        {
            string ext = grammar.FileExtensions.FirstOrDefault() ?? "txt";
            string langId = grammar.LanguageId;
            
            // Get simple fallback/fixture text
            string code = $"// Minimal reality check code for {langId}\n";
            if (langId == "python") code = "def test():\n    pass\n";
            else if (langId == "csharp") code = "public class T { void M() {} }";

            string filePath = Path.Combine(_tempDir, $"diag_test_{langId}.{ext}");
            File.WriteAllText(filePath, code);

            try
            {
                var report = _pipeline.ProcessFile(filePath, code, "reality_diagnostic_scope");

                Assert.NotNull(report);
                Assert.NotNull(report.CognitiveVerdict);

                var sig = report.CognitiveVerdict?.ProvenanceChain?.FinalSignature;
                var displaySig = !string.IsNullOrEmpty(sig) ? (sig.Length >= 16 ? sig[..16] : sig) : "N/A";

                _output.WriteLine($"[LANG: {langId.ToUpperInvariant()}] Ext: .{ext} | Status: {report.CognitiveVerdict?.FinalStatus} | Nodes: {report.CognitiveVerdict?.ProvenanceChain?.Nodes.Count ?? 0} | Sig: {displaySig}");
                successCount++;
            }
            catch (Exception ex)
            {
                _output.WriteLine($"[LANG: {langId.ToUpperInvariant()}] FAILED with exception: {ex.Message}");
                throw; // Rethrow to fail the test and notify us
            }
        }

        sw.Stop();
        _output.WriteLine($"==================================================");
        _output.WriteLine($"Total Analysed Languages: {successCount}/{grammars.Count}");
        _output.WriteLine($"Total Processing Latency for all languages: {sw.Elapsed.TotalMilliseconds:F1}ms");
        _output.WriteLine($"==================================================");

        Assert.Equal(grammars.Count, successCount);
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
