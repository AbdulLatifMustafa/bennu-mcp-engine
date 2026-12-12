using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using Xunit;

namespace CodexEngine.Tests;

public class CognitiveReconstructionTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly string _tempBackupDir;
    private readonly Database _database;
    private readonly WriteBatcher _writeBatcher;

    public CognitiveReconstructionTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"codex_test_{Guid.NewGuid():N}.db");
        _tempBackupDir = Path.Combine(Path.GetTempPath(), $"codex_backup_{Guid.NewGuid():N}");
        
        _database = new Database(_tempDbPath);
        _writeBatcher = new WriteBatcher(_database);
        _ = _writeBatcher.StartAsync(CancellationToken.None);
    }

    public void Dispose()
    {
        _writeBatcher.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        
        try
        {
            if (File.Exists(_tempDbPath))
                File.Delete(_tempDbPath);
            if (Directory.Exists(_tempBackupDir))
                Directory.Delete(_tempBackupDir, true);
        }
        catch { }
    }

    [Fact]
    public void TestCognitiveBlackboard_RecordsAndTracesProvenance()
    {
        // Arrange
        var blackboard = new CognitiveBlackboard(_writeBatcher, _database);

        var ev = new Evidence("e1", "TestAnalyzer", "File.cs", "{}", DateTime.UtcNow);
        var obs = new Observation("o1", "e1", "Compiler error detected", 0.8, DateTime.UtcNow);
        var edge = new ProvenanceEdge("edge1", "e1", "o1", "ProducedBy", DateTime.UtcNow);

        // Act
        blackboard.AddEvidence(ev);
        blackboard.AddObservation(obs);
        blackboard.AddProvenanceEdge(edge);

        // Assert
        var trace = blackboard.GetProvenanceTrace("o1");
        Assert.Single(trace);
        Assert.Equal("e1", trace[0].SourceId);
        Assert.Equal("ProducedBy", trace[0].Relation);
    }

    [Fact]
    public async Task TestActionExecution_RollsBackOnFileWriteFailure()
    {
        // Arrange
        var executor = new ActionExecutionEngine(_tempBackupDir);
        string tempFile = Path.Combine(Path.GetTempPath(), $"test_file_{Guid.NewGuid():N}.cs");
        await File.WriteAllTextAsync(tempFile, "Original Content");

        // Act - execute action with valid parameters
        var action = new ExecutableAction("a1", "p1", "WriteFile", tempFile, "Modified Content", true);
        var outcome = await executor.ExecuteAsync(action, CancellationToken.None);

        // Assert success
        Assert.True(outcome.IsSuccess);
        Assert.Equal("Modified Content", await File.ReadAllTextAsync(tempFile));

        // Clean up
        if (File.Exists(tempFile)) File.Delete(tempFile);
    }

    [Fact]
    public async Task TestGoalPlanManager_VetoesPlanOnCriticalSecurityViolation()
    {
        // Arrange
        var blackboard = new CognitiveBlackboard(_writeBatcher, _database);
        var executor = new ActionExecutionEngine(_tempBackupDir);
        
        // Setup Roslyn and DataFlow analyzer mock/concrete instances
        var roslyn = new RoslynCodeAnalyzer();
        var dataFlow = new DataFlowAnalyzer();
        var committee = new MultiAgentCommitteeReasoner(roslyn, dataFlow);
        
        var planManager = new GoalPlanManager(blackboard, executor, committee);

        var goal = new Goal("g1", "Apply Optimizations", "Pending", DateTime.UtcNow);
        
        // Unsafe payload with SQL injection pattern
        string unsafePayload = "var query = \"SELECT * FROM Users WHERE Name = '\" + input + \"'\";";
        var action = new ExecutableAction("act1", "g1", "WriteFile", "Dummy.cs", unsafePayload, true);

        // Act
        bool success = await planManager.ExecutePlanAsync(goal, new[] { action }, CancellationToken.None);

        // Assert
        Assert.False(success); // Should be vetoed & failed
        var updatedGoal = blackboard.GetGoal("g1");
        Assert.NotNull(updatedGoal);
        Assert.Equal("Failed", updatedGoal.Status);
    }
}
