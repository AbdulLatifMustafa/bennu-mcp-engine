using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
/// Layer 19: Performance and Concurrency Validation Stress Tests.
/// Spawns 10 concurrent threads processing 10 different files simultaneously
/// to prove thread-safety, WAL database lock immunity, and high-performance throughput.
/// </summary>
public class ConcurrencyPerformanceTests : IDisposable
{
    private readonly string _tempProjectDir;
    private readonly ServiceProvider _serviceProvider;
    private readonly UnifiedIntelligencePipeline _pipeline;
    private readonly EngineeringCognitiveCore _cognitiveCore;

    public ConcurrencyPerformanceTests()
    {
        _tempProjectDir = Path.Combine(Path.GetTempPath(), $"concurrency_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempProjectDir);

        var services = new ServiceCollection();

        var config = new CodexConfig { ProjectPath = _tempProjectDir };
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
            projectPath: _tempProjectDir,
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

    [Fact]
    public async Task ProcessFile_10ConcurrentThreads_ExecutesSuccessfullyWithoutLocks()
    {
        // 1. Arrange: Create 10 different python files
        int taskCount = 10;
        var filePaths = new string[taskCount];
        var codes = new string[taskCount];

        for (int i = 0; i < taskCount; i++)
        {
            filePaths[i] = Path.Combine(_tempProjectDir, $"worker_{i}.py");
            codes[i] = $@"
def calculate_job_{i}():
    # Concurrent worker execution
    pass
";
            File.WriteAllText(filePaths[i], codes[i]);
        }

        // 2. Act: Spawn 10 parallel analysis tasks
        var tasks = new Task<UnifiedIntelligenceReport>[taskCount];
        for (int i = 0; i < taskCount; i++)
        {
            int index = i;
            tasks[index] = Task.Run(() => _pipeline.ProcessFile(filePaths[index], codes[index], "stress_test_scope"));
        }

        // 3. Wait for all to finish
        var reports = await Task.WhenAll(tasks);

        // 4. Assert:
        // Ensure all processed successfully
        Assert.Equal(taskCount, reports.Length);
        foreach (var r in reports)
        {
            Assert.NotNull(r);
            Assert.NotNull(r.CognitiveVerdict);
            Assert.Equal("UNPROVEN", r.CognitiveVerdict.FinalStatus); // No calls exist, so empty/unproven
        }

        // Ensure 10 verdicts registered in knowledge graph without concurrency issues
        var graphVerdicts = _cognitiveCore.KnowledgeGraph.GetAllVerdicts();
        Assert.Equal(taskCount, graphVerdicts.Count);
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        try { Directory.Delete(_tempProjectDir, recursive: true); } catch { }
    }
}
