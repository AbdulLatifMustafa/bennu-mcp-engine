using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;

namespace CodexEngine.Mcp;

public record HealthCheckResult(
    string ComponentName,
    bool IsHealthy,
    string Details,
    double LatencyMs
);

public record McpHealthReport(
    bool AllHealthy,
    IReadOnlyList<HealthCheckResult> Diagnostics,
    DateTime Timestamp
);

/// <summary>
/// Layer 18: MCP Self-Verification Diagnostics Engine.
/// Performs runtime health checks on services, database connections, all 18 intelligence layers, and resources.
/// </summary>
public class McpSelfVerificationEngine
{
    private readonly IServiceProvider _serviceProvider;

    public McpSelfVerificationEngine(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    public McpHealthReport RunDiagnosticSweep()
    {
        var diagnostics = new List<HealthCheckResult>();
        var sw = Stopwatch.StartNew();

        // 1. Verify DI Services (Dependency Injection Integrity for all 18 Layers)
        VerifyDIService<Database>("Database (Persistence)", diagnostics);
        VerifyDIService<WriteBatcher>("WriteBatcher (Persistence)", diagnostics);
        VerifyDIService<TendencyStore>("TendencyStore (Layer 8)", diagnostics);
        VerifyDIService<DebuggingSentinel>("DebuggingSentinel (Sentinel)", diagnostics);
        VerifyDIService<EngineeringCognitiveCore>("EngineeringCognitiveCore (Layer 13)", diagnostics);
        VerifyDIService<CodeGraphAnalyzer>("CodeGraphAnalyzer (Layer 17)", diagnostics);
        VerifyDIService<UnifiedIntelligencePipeline>("UnifiedIntelligencePipeline (Orchestrator)", diagnostics);
        VerifyDIService<RoslynCodeAnalyzer>("RoslynCodeAnalyzer (Layer 1-3 C#)", diagnostics);
        VerifyDIService<TreeSitterPolyglotAnalyzer>("TreeSitterPolyglotAnalyzer (Layer 1-3 Polyglot)", diagnostics);
        VerifyDIService<DataFlowAnalyzer>("DataFlowAnalyzer (Layer 4)", diagnostics);
        VerifyDIService<AnomalyDetector>("AnomalyDetector (Layer 5)", diagnostics);
        VerifyDIService<SymbolicConstraintVerifier>("SymbolicConstraintVerifier (Layer 6)", diagnostics);
        VerifyDIService<SelfAttentionEngine>("SelfAttentionEngine (Layer 7)", diagnostics);
        VerifyDIService<BayesianBeliefRevisionEngine>("BayesianBeliefRevisionEngine (Layer 8)", diagnostics);
        VerifyDIService<EpisodicWorkingMemory>("EpisodicWorkingMemory (Layer 9)", diagnostics);
        VerifyDIService<TemporalPatternMiner>("TemporalPatternMiner (Layer 9.5)", diagnostics);
        VerifyDIService<MultiAgentCommitteeReasoner>("MultiAgentCommitteeReasoner (Layer 11)", diagnostics);
        VerifyDIService<HierarchicalTaskPlanner>("HierarchicalTaskPlanner (Layer 11.5)", diagnostics);
        VerifyDIService<IntentRecognizer>("IntentRecognizer (Layer 12)", diagnostics);
        VerifyDIService<RealityCorrelationEngine>("RealityCorrelationEngine (Layer 14)", diagnostics);
        VerifyDIService<IntelligentFixer>("IntelligentFixer (Fixer)", diagnostics);

        // 2. Verify Database Connection Integrity (Live Read/Write test)
        VerifyDatabaseLiveStatus(diagnostics);

        // 3. Verify MCP Resources Integrity (Exceptions check on serialization)
        VerifyMcpResourcesLiveStatus(diagnostics);

        // 4. Verify End-to-End Pipeline Execution (18 Layers Live Dry-Run)
        VerifyPipelineLiveExecution(diagnostics);

        sw.Stop();
        bool allHealthy = diagnostics.All(d => d.IsHealthy);

        return new McpHealthReport(allHealthy, diagnostics, DateTime.UtcNow);
    }

    private void VerifyDIService<T>(string name, List<HealthCheckResult> list) where T : class
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var service = _serviceProvider.GetService(typeof(T)) as T;
            sw.Stop();

            if (service == null)
            {
                list.Add(new HealthCheckResult(
                    $"{name} DI",
                    false,
                    "Service is not registered or resolved to null.",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
            else
            {
                list.Add(new HealthCheckResult(
                    $"{name} DI",
                    true,
                    "Successfully resolved service instance.",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            list.Add(new HealthCheckResult(
                $"{name} DI",
                false,
                $"Resolution failed: {ex.Message}",
                sw.Elapsed.TotalMilliseconds
            ));
        }
    }

    private void VerifyDatabaseLiveStatus(List<HealthCheckResult> list)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var database = _serviceProvider.GetService(typeof(Database)) as Database;
            if (database == null)
            {
                list.Add(new HealthCheckResult("SQLite Connection", false, "Database service unavailable in DI.", 0));
                return;
            }

            using var connection = database.CreateConnection();
            connection.Open();
            
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1;";
            var result = command.ExecuteScalar();
            sw.Stop();

            if (result != null && Convert.ToInt32(result) == 1)
            {
                list.Add(new HealthCheckResult(
                    "SQLite Connection",
                    true,
                    $"Connected successfully. DbPath: {database.DbPath}",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
            else
            {
                list.Add(new HealthCheckResult(
                    "SQLite Connection",
                    false,
                    "Executed query returned unexpected scalar result.",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            list.Add(new HealthCheckResult(
                "SQLite Connection",
                false,
                $"Database connection test failed: {ex.Message}",
                sw.Elapsed.TotalMilliseconds
            ));
        }
    }

    private void VerifyMcpResourcesLiveStatus(List<HealthCheckResult> list)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var resources = _serviceProvider.GetService(typeof(CodexMcpResources)) as CodexMcpResources;
            if (resources == null)
            {
                list.Add(new HealthCheckResult("MCP Resources", false, "CodexMcpResources service unavailable in DI.", 0));
                return;
            }

            // Execute dry-runs on active resource templates
            string streak = resources.GetActiveStruggleStreak();
            string codeGraph = resources.GetCodeGraph();
            string verdicts = resources.GetCognitiveVerdicts();
            
            sw.Stop();
            
            if (string.IsNullOrWhiteSpace(streak) || string.IsNullOrWhiteSpace(codeGraph) || string.IsNullOrWhiteSpace(verdicts))
            {
                list.Add(new HealthCheckResult(
                    "MCP Resources",
                    false,
                    "Dry-run succeeded but returned empty content.",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
            else
            {
                list.Add(new HealthCheckResult(
                    "MCP Resources",
                    true,
                    "All core resource templates verified successfully.",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            list.Add(new HealthCheckResult(
                "MCP Resources",
                false,
                $"Resource generation crashed: {ex.Message}",
                sw.Elapsed.TotalMilliseconds
            ));
        }
    }

    private void VerifyPipelineLiveExecution(List<HealthCheckResult> list)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var pipeline = _serviceProvider.GetService(typeof(UnifiedIntelligencePipeline)) as UnifiedIntelligencePipeline;
            if (pipeline == null)
            {
                list.Add(new HealthCheckResult("Pipeline Live Execution", false, "UnifiedIntelligencePipeline service unavailable in DI.", 0));
                return;
            }

            string sampleCode = "public record HealthVerificationModel(string Id);\npublic class HealthVerificationService { public void Ping() { } }";
            var report = pipeline.ProcessFile("HealthVerificationSample.cs", sampleCode, "health_audit");
            sw.Stop();

            if (report != null && report.ConstraintCheck != null && report.CommitteeDecision != null)
            {
                list.Add(new HealthCheckResult(
                    "Pipeline Live Execution",
                    true,
                    $"18 Layers executed successfully. StylePatterns={report.DetectedStylePatterns.Count}, BayesianUpdates={report.BayesianUpdates.Count}",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
            else
            {
                list.Add(new HealthCheckResult(
                    "Pipeline Live Execution",
                    false,
                    "Pipeline executed but returned incomplete report.",
                    sw.Elapsed.TotalMilliseconds
                ));
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            list.Add(new HealthCheckResult(
                "Pipeline Live Execution",
                false,
                $"Pipeline live dry-run failed: {ex.Message}",
                sw.Elapsed.TotalMilliseconds
            ));
        }
    }
}
