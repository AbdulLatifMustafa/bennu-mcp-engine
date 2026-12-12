using System.Collections.Generic;
using CodexEngine.Learning;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for full Cognitive Intelligence Suite (Episodic & Working Memory, Causal Inference, HTN Planner, Bidirectional Predictive Coder, Contrastive Learning, Bayesian Belief Revision).
/// </summary>
public class CognitiveIntelligenceSuiteTests
{
    [Fact]
    public void TestEpisodicWorkingMemory_ManagesBufferAndEpisodes()
    {
        var memory = new EpisodicWorkingMemory(maxWorkingMemorySize: 5);
        for (int i = 0; i < 10; i++)
        {
            memory.PushWorkingContext($"File_{i}.cs", $"hash_{i}");
        }

        var working = memory.GetWorkingMemorySnapshot();
        Assert.Equal(5, working.Count);

        memory.RecordEpisodicEntry("global", "Refactored user service", new[] { "UserService.cs" }, buildSuccess: true);
        var episodes = memory.RecallEpisodicEntries("UserService.cs");

        Assert.NotEmpty(episodes);
        Assert.True(episodes[0].BuildSuccess);
    }

    [Fact]
    public void TestCausalInferenceEngine_EvaluatesDoCalculus()
    {
        var causalEngine = new CausalInferenceEngine();
        causalEngine.RecordObservation("UseHttpClient", "AddAsyncAwait", "ContextWeb", effectObserved: true);
        causalEngine.RecordObservation("UseHttpClient", "AddAsyncAwait", "ContextWeb", effectObserved: true);

        var result = causalEngine.EvaluateCausalEffect("UseHttpClient", "AddAsyncAwait");
        Assert.NotNull(result);
        Assert.True(result.CausalDoProbability > 0.0);
    }

    [Fact]
    public void TestHierarchicalTaskPlanner_CreatesPlan()
    {
        var planner = new HierarchicalTaskPlanner();
        var result = planner.CreatePlan("Refactor Payment API", new[] { "Models/PaymentModel.cs", "Services/PaymentService.cs" });

        Assert.NotNull(result);
        Assert.Equal("Refactor Payment API", result.GoalTitle);
        Assert.True(result.TotalTasks > 0);
        Assert.Equal(3, result.RootNode.SubTasks.Count);
    }

    [Fact]
    public void TestBidirectionalPredictiveCoder_UpdatesConfidence()
    {
        var coder = new BidirectionalPredictiveCoder(learningRate: 0.20);
        var result = coder.ProcessTokenPrediction("public class UserModel", "record");

        Assert.NotNull(result);
        Assert.Equal("record", result.PredictedToken);
        Assert.Equal(0.0, result.PredictionError);
        Assert.True(result.UpdatedConfidence > 0.50);
    }

    [Fact]
    public void TestContrastiveLearningEngine_EvaluatesInfoNceLoss()
    {
        var engine = new ContrastiveLearningEngine(temperature: 0.5);
        double[] anchor = new[] { 1.0, 0.0, 0.0 };
        double[] positive = new[] { 0.9, 0.1, 0.0 };
        var negatives = new List<double[]> { new[] { 0.0, 1.0, 0.0 }, new[] { 0.0, 0.0, 1.0 } };

        var result = engine.EvaluateContrastiveLoss(anchor, positive, negatives);
        Assert.NotNull(result);
        Assert.True(result.InfoNceLoss >= 0.0);
        Assert.True(result.IsRewardAssigned);
    }

    [Fact]
    public void TestBayesianBeliefRevisionEngine_UpdatesPosterior()
    {
        var engine = new BayesianBeliefRevisionEngine();
        var result = engine.ReviseBelief("prefers_record_types", matchesObservation: true);

        Assert.NotNull(result);
        Assert.True(result.PosteriorProbability > result.PriorProbability);
    }
}
