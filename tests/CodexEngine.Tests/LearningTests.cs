using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Persistence;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CodexEngine.Tests;

public class LearningTests
{
    [Fact]
    public void BetaTendency_InitialAndObserve_CalculatesCorrectly()
    {
        var tendency = new BetaTendency();
        Assert.Equal(1.0, tendency.Alpha);
        Assert.Equal(1.0, tendency.Beta);
        Assert.Equal(0.5, tendency.Probability);
        Assert.Equal(2.0, tendency.Confidence);

        tendency.Observe(true);
        Assert.Equal(2.0, tendency.Alpha);
        Assert.Equal(1.0, tendency.Beta);
        Assert.Equal(2.0 / 3.0, tendency.Probability);
        Assert.Equal(3.0, tendency.Confidence);

        tendency.Observe(false);
        Assert.Equal(2.0, tendency.Alpha);
        Assert.Equal(2.0, tendency.Beta);
        Assert.Equal(0.5, tendency.Probability);
        Assert.Equal(4.0, tendency.Confidence);
    }

    [Fact]
    public void DecayCalculator_EffectiveProbability_DecaysTowardPrior()
    {
        double alpha = 20.0;
        double beta = 5.0;
        DateTime now = DateTime.UtcNow;

        // Immediate probability: 20 / 25 = 0.8
        double immediateProb = DecayCalculator.EffectiveProbability(alpha, beta, now, tauDays: 30);
        Assert.InRange(immediateProb, 0.799, 0.801);

        // After 30 days (1 tau): weight = exp(-1) ≈ 0.367879
        DateTime oneTauLater = now.AddDays(-30);
        double oneTauProb = DecayCalculator.EffectiveProbability(alpha, beta, oneTauLater, tauDays: 30);
        Assert.True(oneTauProb < 0.80);
        Assert.True(oneTauProb > 0.50);

        // After 300 days (10 tau): weight ≈ 0, probability should approach 0.5 (Beta(1,1))
        DateTime tenTauLater = now.AddDays(-300);
        double decayedProb = DecayCalculator.EffectiveProbability(alpha, beta, tenTauLater, tauDays: 30);
        Assert.InRange(decayedProb, 0.49, 0.51);
    }

    [Fact]
    public void MarkovBehavior_RecordAndPredict_WorksWithConfidenceThreshold()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"codex_test_markov_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var markov = new MarkovBehavior(batcher);

            // Record transitions: A -> B 8 times, A -> C 2 times
            for (int i = 0; i < 8; i++)
            {
                markov.RecordTransition("FileA.cs", "FileB.cs");
            }
            for (int i = 0; i < 2; i++)
            {
                markov.RecordTransition("FileA.cs", "FileC.cs");
            }

            // P(FileB | FileA) = 8/10 = 0.8
            string? predictionHigh = markov.PredictNext("FileA.cs", minConfidence: 0.4);
            Assert.Equal("FileB.cs", predictionHigh);

            // If minConfidence is 0.9, 0.8 < 0.9 => returns null
            string? predictionTooHigh = markov.PredictNext("FileA.cs", minConfidence: 0.9);
            Assert.Null(predictionTooHigh);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
        }
    }

    [Fact]
    public void TendencyStore_FiltersStatisticalNoise_WhenConfidenceLessThan20()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"codex_test_tendency_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);

            string scope = "dev_scope";
            string dimLowConfidence = "tabs_vs_spaces";
            string dimHighConfidence = "csharp_style";

            // Observe 5 times -> Confidence = 2 (prior Beta(1,1)) + 5 = 7 (< 20)
            for (int i = 0; i < 5; i++)
            {
                store.Observe(scope, dimLowConfidence, accepted: true);
            }

            // Observe 20 times -> Confidence = 2 + 20 = 22 (>= 20)
            for (int i = 0; i < 20; i++)
            {
                store.Observe(scope, dimHighConfidence, accepted: true);
            }

            var profile = store.GetTendencyProfile(scope);

            // dimLowConfidence should be filtered out (Confidence 7 < 20)
            Assert.False(profile.ContainsKey(dimLowConfidence));

            // dimHighConfidence should be included (Confidence 22 >= 20)
            Assert.True(profile.ContainsKey(dimHighConfidence));
            Assert.True(profile[dimHighConfidence] > 0.8);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
        }
    }
}
