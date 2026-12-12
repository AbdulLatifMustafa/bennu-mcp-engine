using System;
using System.Collections.Generic;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Comprehensive integration test for the Unified Intelligence Pipeline connecting all 12 intelligence layers.
/// </summary>
public class UnifiedPipelineIntegrationTests
{
    [Fact]
    public void TestUnifiedPipeline_ExecutesAll12LayersSuccessfully()
    {
        var config = new CodexConfig { ProjectPath = AppContext.BaseDirectory };
        var ignoreFilter = new IgnoreFilter(config);
        var database = new Database(config);
        var writeBatcher = new WriteBatcher(database);
        var tendencyStore = new TendencyStore(writeBatcher, database);
        var sentinel = new DebuggingSentinel();

        var roslyn = new RoslynCodeAnalyzer();
        var polyglot = new TreeSitterPolyglotAnalyzer(roslyn);
        var dataFlow = new DataFlowAnalyzer();
        var anomaly = new AnomalyDetector(sentinel);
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

        var pipeline = new UnifiedIntelligencePipeline(
            roslyn, polyglot, dataFlow, anomaly, constraint, attention, bayesian,
            episodic, meta, committee, intent, tendencyStore, vectorCache, thompson, graph);

        string sampleCSharpCode = """
            using System;
            using System.Threading.Tasks;

            public record PaymentModel(string Id, decimal Amount);

            public class PaymentService {
                public async Task ProcessAsync() {
                    await Task.CompletedTask;
                }
            }
            """;

        var report = pipeline.ProcessFile("PaymentService.cs", sampleCSharpCode, "project");

        Assert.NotNull(report);
        Assert.Equal("PaymentService.cs", report.FilePath);
        Assert.NotEmpty(report.DetectedStylePatterns);
        Assert.NotNull(report.ConstraintCheck);
        Assert.True(report.ConstraintCheck.AllConstraintsSatisfied);
        Assert.NotEmpty(report.BayesianUpdates);
        Assert.NotEmpty(report.WorkingMemorySnapshot);
        Assert.NotNull(report.CommitteeDecision);
        Assert.True(report.CommitteeDecision.FinalApproved);
        Assert.NotNull(report.Intent);
    }
}
