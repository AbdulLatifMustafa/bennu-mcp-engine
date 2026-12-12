using System.Collections.Generic;
using CodexEngine.Learning;
using CodexEngine.Persistence;
using CodexEngine.Watcher;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for Advanced Deep Semantic Intelligence Suite (Self-Attention, Code Graph GCN, Thompson Sampling, Cascade Simulator, Local Vector Cache).
/// </summary>
public class AdvancedIntelligenceTests
{
    [Fact]
    public void TestSelfAttentionEngine_ComputesAttentionMatrix()
    {
        var attentionEngine = new SelfAttentionEngine();
        var tokens = new[] { "public", "class", "User", "async", "Task" };

        var result = attentionEngine.ComputeAttention(tokens);
        Assert.NotNull(result);
        Assert.Equal(5, result.Tokens.Count);
        Assert.NotEmpty(result.HighlightedContext);
        Assert.True(result.HighlightedContext[0].Weight > 0.0);
    }

    [Fact]
    public void TestCodeGraphAnalyzer_ComputesGcnNodeImportance()
    {
        var graphAnalyzer = new CodeGraphAnalyzer();
        graphAnalyzer.AddDependency("AuthService", "UserRepository");
        graphAnalyzer.AddDependency("AuthService", "TokenGenerator");
        graphAnalyzer.AddDependency("UserController", "AuthService");

        var result = graphAnalyzer.AnalyzeGraph();
        Assert.NotNull(result);
        Assert.Equal(4, result.Nodes.Count);
        Assert.True(result.ImportanceScores.ContainsKey("AuthService"));
        Assert.True(result.ImportanceScores["AuthService"] > 0.0);
        Assert.True(result.GraphDensity > 0.0);
    }

    [Fact]
    public void TestThompsonSamplingLearner_SamplesOptimalPreference()
    {
        var learner = new ThompsonSamplingLearner();
        var candidates = new List<(string Dimension, double Alpha, double Beta)>
        {
            ("prefers_record_types", 25.0, 2.0),
            ("prefers_async_await", 20.0, 3.0),
            ("class_types", 3.0, 15.0)
        };

        var result = learner.SelectOptimalPreference(candidates);
        Assert.NotNull(result);
        Assert.True(result.SelectedDimension == "prefers_record_types" || result.SelectedDimension == "prefers_async_await");
        Assert.True(result.SampledProbability > 0.50);
    }

    [Fact]
    public void TestCascadeRefactoringSimulator_PredictsImpact()
    {
        var simulator = new CascadeRefactoringSimulator();
        string orig = "public class UserModel { public string Name { get; set; } }";
        string proposed = "public record UserModel { public string Name { get; set; } }";
        var dependents = new[] { "Services/UserModelService.cs", "Controllers/UserModelController.cs" };

        var result = simulator.SimulateRefactoring("UserModel.cs", orig, proposed, dependents);
        Assert.NotNull(result);
        Assert.True(result.DryRunBuildPassed);
        Assert.NotEmpty(result.AffectedDependentFiles);
        Assert.True(result.RefactoringRiskScore >= 0.0);
    }

    [Fact]
    public void TestLocalVectorSemanticCache_FindsSimilarFix()
    {
        var cache = new LocalVectorSemanticCache();
        string solution = "public record UserModel { public string Name { get; set; } }";
        cache.Store("UserModel_Fix", solution);

        string query = "public class UserModel { public string Name { get; set; } }";
        var match = cache.FindSimilarFix(query, minSimilarityThreshold: 0.50);

        Assert.NotNull(match);
        Assert.Equal("UserModel_Fix", match.Key);
        Assert.Equal(solution, match.SolutionCode);
    }
}
