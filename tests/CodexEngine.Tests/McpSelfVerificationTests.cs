using System;
using System.IO;
using System.Linq;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Layer 18: MCP Self-Verification and Live Diagnostic Sweep Tests.
/// Proves correct health scoring of core components, database status checks, 
/// and degraded system warning handling.
/// </summary>
public class McpSelfVerificationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly ServiceProvider _serviceProvider;
    private readonly McpSelfVerificationEngine _verificationEngine;

    public McpSelfVerificationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"mcp_self_verify_{Guid.NewGuid():N}");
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
        services.AddSingleton<IntelligentFixer>();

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
            cognitiveCore: sp.GetRequiredService<EngineeringCognitiveCore>()
        ));

        services.AddSingleton<DebuggingSentinel>(sp => new DebuggingSentinel(
            config: sp.GetRequiredService<CodexConfig>(),
            thresholds: null,
            errorBudget: sp.GetRequiredService<AdaptiveErrorBudget>(),
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>()));

        services.AddSingleton<CodexMcpResources>(sp => new CodexMcpResources(
            tendencyStore: sp.GetRequiredService<TendencyStore>(),
            sentinel: sp.GetRequiredService<DebuggingSentinel>(),
            config: sp.GetRequiredService<CodexConfig>(),
            cognitiveCore: sp.GetRequiredService<EngineeringCognitiveCore>(),
            codeGraph: sp.GetRequiredService<CodeGraphAnalyzer>(),
            verificationEngine: sp.GetRequiredService<McpSelfVerificationEngine>()
        ));

        services.AddSingleton<McpSelfVerificationEngine>();

        _serviceProvider = services.BuildServiceProvider();
        _verificationEngine = _serviceProvider.GetRequiredService<McpSelfVerificationEngine>();
    }

    [Fact]
    public void RunDiagnosticSweep_ReturnsHealthyReport_InCorrectEnvironment()
    {
        // Act
        var report = _verificationEngine.RunDiagnosticSweep();

        // Assert
        Assert.NotNull(report);
        Assert.True(report.AllHealthy, "All components should report as healthy in a clean startup environment.");
        Assert.NotEmpty(report.Diagnostics);

        // Verify Database check
        var dbCheck = report.Diagnostics.FirstOrDefault(d => d.ComponentName == "SQLite Connection");
        Assert.NotNull(dbCheck);
        Assert.True(dbCheck.IsHealthy);
        Assert.True(dbCheck.LatencyMs >= 0);
    }

    [Fact]
    public void RunDiagnosticSweep_DetectsDegradedDatabaseStatus_IfConnectionFails()
    {
        // Setup degraded context: build service provider with a closed/missing database configuration
        var services = new ServiceCollection();
        
        // Pass a directory containing invalid characters to guarantee a filesystem write failure
        services.AddSingleton<Database>(sp => new Database(Path.Combine(_tempDir, "degraded_db_?*<>|/codex.db")));
        services.AddSingleton<McpSelfVerificationEngine>();

        using var badProvider = services.BuildServiceProvider();
        var badEngine = badProvider.GetRequiredService<McpSelfVerificationEngine>();

        // Act
        var report = badEngine.RunDiagnosticSweep();

        // Assert
        Assert.NotNull(report);
        Assert.False(report.AllHealthy, "System must report unhealthy status due to failing SQLite connection setup.");
        
        var dbCheck = report.Diagnostics.FirstOrDefault(d => d.ComponentName == "SQLite Connection");
        Assert.NotNull(dbCheck);
        Assert.False(dbCheck.IsHealthy);
        Assert.Contains("test failed", dbCheck.Details);
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
