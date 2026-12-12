using CodexEngine.Learning;
using Xunit;

namespace CodexEngine.Tests;

public class BetaTendencyTests
{
    [Fact]
    public void DefaultConstructor_InitializesToBeta1_1()
    {
        var tendency = new BetaTendency();

        Assert.Equal(1.0, tendency.Alpha);
        Assert.Equal(1.0, tendency.Beta);
        Assert.Equal(0.5, tendency.Probability);
        Assert.Equal(2.0, tendency.Confidence);
    }

    [Fact]
    public void Observe_TrueAndFalse_UpdatesAlphaAndBetaCorrectly()
    {
        var tendency = new BetaTendency();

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
    public void CustomConstructor_ClampsMinimumValues()
    {
        var tendency = new BetaTendency(10.0, 5.0);

        Assert.Equal(10.0, tendency.Alpha);
        Assert.Equal(5.0, tendency.Beta);
        Assert.Equal(10.0 / 15.0, tendency.Probability);
        Assert.Equal(15.0, tendency.Confidence);
    }

    [Fact]
    public void DecayCalculator_DecaysTowardPriorOverTime()
    {
        double alpha = 20.0;
        double beta = 5.0;
        DateTime now = DateTime.UtcNow;

        double probNow = DecayCalculator.EffectiveProbability(alpha, beta, now, tauDays: 30.0);
        Assert.InRange(probNow, 0.799, 0.801);

        DateTime oneTauLater = now.AddDays(-30);
        double probOneTau = DecayCalculator.EffectiveProbability(alpha, beta, oneTauLater, tauDays: 30.0);
        Assert.True(probOneTau < 0.80);
        Assert.True(probOneTau > 0.50);

        DateTime tenTauLater = now.AddDays(-300);
        double probTenTau = DecayCalculator.EffectiveProbability(alpha, beta, tenTauLater, tauDays: 30.0);
        Assert.InRange(probTenTau, 0.49, 0.51);
    }
}
