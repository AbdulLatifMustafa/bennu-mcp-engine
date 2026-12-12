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
/// Layer 17: Incremental Project-Wide Graph Integration Tests.
/// Proves cross-file dependency resolution, dynamic invalidation on file mutation,
/// and GCN bottleneck centrality calculations.
/// </summary>
public class IncrementalCodeGraphTests : IDisposable
{
    private readonly string _tempProjectDir;
    private readonly ServiceProvider _serviceProvider;
    private readonly UnifiedIntelligencePipeline _pipeline;
    private readonly CodeGraphAnalyzer _codeGraph;

    public IncrementalCodeGraphTests()
    {
        _tempProjectDir = Path.Combine(Path.GetTempPath(), $"inc_codegraph_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempProjectDir);

        var services = new ServiceCollection();
        
        // Setup minimal mock configurations and DI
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
            cognitiveCore: sp.GetRequiredService<EngineeringCognitiveCore>()
        ));

        _serviceProvider = services.BuildServiceProvider();
        _pipeline = _serviceProvider.GetRequiredService<UnifiedIntelligencePipeline>();
        _codeGraph = _serviceProvider.GetRequiredService<CodeGraphAnalyzer>();
    }

    [Fact]
    public void IncrementalGraph_ExtractsCrossFileDependencies_AndCalculatesGcnRankings()
    {
        string file1 = Path.Combine(_tempProjectDir, "database.py");
        string file2 = Path.Combine(_tempProjectDir, "auth.py");

        // 1. Write file1 (database) declaring "query_records"
        string code1 = @"
def query_records():
    pass
";
        File.WriteAllText(file1, code1);
        _pipeline.ProcessFile(file1, code1, "dev_scope");

        // 2. Write file2 (auth) calling "query_records"
        string code2 = @"
def authenticate():
    query_records()
";
        File.WriteAllText(file2, code2);
        _pipeline.ProcessFile(file2, code2, "dev_scope");

        // 3. Verify cross-file dependency mapping: auth depends on database
        var graphResult = _codeGraph.AnalyzeGraph();
        
        // Assert the files exist in the dependency list
        var nodes = graphResult.Nodes;
        Assert.True(nodes.Count >= 2, "Graph must contain at least 2 files (nodes).");

        var file2Node = nodes.FirstOrDefault(n => n.NodeId.Equals(file2, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(file2Node);
        
        // Verify undirected edge link
        Assert.Contains(file1, file2Node.Neighbors);

        // 4. Verify GCN Importance Rankings (bottle-necks have higher scores)
        var scores = graphResult.ImportanceScores;
        Assert.True(scores.ContainsKey(file1));
        Assert.True(scores[file1] > 0.0);
    }

    [Fact]
    public void IncrementalGraph_InvalidatesStaleDependencies_OnMutation()
    {
        string file1 = Path.Combine(_tempProjectDir, "helper.py");
        string file2 = Path.Combine(_tempProjectDir, "main.py");

        string code1 = "def help_me():\n    pass\n";
        File.WriteAllText(file1, code1);
        _pipeline.ProcessFile(file1, code1, "dev_scope");

        // First version of main calling helper
        string code2A = "def run():\n    help_me()\n";
        File.WriteAllText(file2, code2A);
        _pipeline.ProcessFile(file2, code2A, "dev_scope");

        // Verify dependency exists
        var result1 = _codeGraph.AnalyzeGraph();
        var mainNode1 = result1.Nodes.FirstOrDefault(n => n.NodeId.Equals(file2, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(mainNode1);
        Assert.Contains(file1, mainNode1.Neighbors);

        // Mutate main to stop calling helper (independent)
        string code2B = "def run():\n    print('independent')\n";
        File.WriteAllText(file2, code2B);
        _pipeline.ProcessFile(file2, code2B, "dev_scope");

        // Verify dependency is removed (invalidation works)
        var result2 = _codeGraph.AnalyzeGraph();
        var mainNode2 = result2.Nodes.FirstOrDefault(n => n.NodeId.Equals(file2, StringComparison.OrdinalIgnoreCase));
        
        if (mainNode2 != null)
        {
            Assert.DoesNotContain(file1, mainNode2.Neighbors);
        }
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        try { Directory.Delete(_tempProjectDir, recursive: true); } catch { }
    }
}
