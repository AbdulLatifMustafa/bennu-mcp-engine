using System.Collections.Generic;
using CodexEngine.Learning;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for Neural Cognitive Reasoning Engine (Hopfield Attractor Energy, Softmax Distribution, Multi-Hypothesis Selection).
/// </summary>
public class CognitiveReasoningEngineTests
{
    [Fact]
    public void TestHopfieldAttractorEnergyCalculation()
    {
        var engine = new CognitiveReasoningEngine();
        var activeStates = new List<string> { "prefers_record_types", "immutable_data" };

        double energy = engine.ComputeHopfieldEnergy(activeStates);
        Assert.True(energy < 0.0, "Expected negative energy for attractor state");
    }

    [Fact]
    public void TestSoftmaxMultiHypothesisReasoning()
    {
        var engine = new CognitiveReasoningEngine(temperature: 0.5);

        var devTendencies = new Dictionary<string, double>
        {
            ["prefers_record_types"] = 0.95,
            ["prefers_async_await"] = 0.90
        };

        var hypotheses = new List<(string Id, string Description, string Code, IReadOnlyList<string> Features)>
        {
            ("H1_Record", "Convert class to record type", "public record UserModel { public string Name { get; set; } }", new[] { "prefers_record_types", "immutable_data" }),
            ("H2_Class", "Keep class type", "public class UserModel { public string Name { get; set; } }", new[] { "class_type" }),
            ("H3_Insecure", "Insecure code with hardcoded key", "public class UserModel { string key = \"password=123456\"; }", new[] { "insecure" })
        };

        var result = engine.ReasonOverHypotheses("UserModel.cs", hypotheses, devTendencies);

        Assert.NotNull(result);
        Assert.Equal("H1_Record", result.SelectedHypothesisId);
        Assert.True(result.BestProbability > 0.40, $"Expected high confidence for H1_Record, got {result.BestProbability}");
        Assert.True(result.EntropyUncertainty >= 0.0);
        Assert.Equal(3, result.Hypotheses.Count);
    }

    [Fact]
    public void TestHopfieldDeterministicSeeding()
    {
        var engine = new CognitiveReasoningEngine();
        var activeFeatures = new[] { "prefers_record_types", "immutable_data", "prefers_async_await" };

        // Run once to get baseline settled energy and iterations
        var (baselineEnergy, baselineIterations) = engine.SettleAttractorState(activeFeatures, maxIterations: 20);

        // Run 50 times to verify absolute, process-safe determinism (seeding reproducibility)
        for (int i = 0; i < 50; i++)
        {
            var (energy, iterations) = engine.SettleAttractorState(activeFeatures, maxIterations: 20);
            
            Assert.Equal(baselineEnergy, energy, precision: 9);
            Assert.Equal(baselineIterations, iterations);
        }
    }
}
