using System;
using System.Threading.Tasks;
using CodexEngine.Core;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for Adaptive Error Budget and Circuit Breaker logic.
/// </summary>
public class AdaptiveErrorBudgetTests
{
    [Fact]
    public void TestBetaBinomialErrorRateCalculation()
    {
        var budget = new AdaptiveErrorBudget();
        string component = "DatabaseStore";

        // Initial state: Beta(1,1) -> ErrorRate = 1/2 = 0.5, Confidence = 2
        var health = budget.GetHealth(component);
        Assert.Equal(0.5, health.ErrorRate);
        Assert.Equal(2.0, health.Confidence);
        Assert.False(health.WarningTriggered);
        Assert.False(health.QuarantineTriggered);

        // Record 9 successes
        for (int i = 0; i < 9; i++)
        {
            budget.RecordSuccess(component);
        }

        // Record 3 failures
        for (int i = 0; i < 3; i++)
        {
            budget.RecordFailure(component);
        }

        // Alpha = 1 + 9 = 10, Beta = 1 + 3 = 4. Total Confidence = 14
        // ErrorRate = 4 / 14 = 0.2857
        health = budget.GetHealth(component);
        Assert.Equal(14.0, health.Confidence);
        Assert.Equal(4.0 / 14.0, health.ErrorRate, precision: 4);
    }

    [Fact]
    public void TestRule1_WarningTriggeredWhenConfidenceOver20AndErrorRateOver10Percent()
    {
        var budget = new AdaptiveErrorBudget();
        string component = "GitWatcherService";

        // Record 20 successes and 5 failures -> Confidence = 27 > 20, ErrorRate = 6/27 = 0.222 > 0.1
        for (int i = 0; i < 20; i++) budget.RecordSuccess(component);
        for (int i = 0; i < 5; i++) budget.RecordFailure(component);

        var health = budget.GetHealth(component);
        Assert.True(health.Confidence > 20);
        Assert.True(health.ErrorRate > 0.10);
        Assert.True(health.WarningTriggered);
    }

    [Fact]
    public void TestRule2_QuarantineTriggeredWhenConfidenceOver50AndErrorRateOver30Percent()
    {
        var budget = new AdaptiveErrorBudget();
        string component = "UnstableParser";

        // Record 30 successes and 25 failures -> Confidence = 57 > 50, ErrorRate = 26/57 = 0.456 > 0.3
        for (int i = 0; i < 30; i++) budget.RecordSuccess(component);
        for (int i = 0; i < 25; i++) budget.RecordFailure(component);

        var health = budget.GetHealth(component);
        Assert.True(health.Confidence > 50);
        Assert.True(health.ErrorRate > 0.30);
        Assert.True(health.QuarantineTriggered);
    }

    [Fact]
    public void TestRule3_CircuitBreakerOpensOnThreeConsecutiveFailures()
    {
        var budget = new AdaptiveErrorBudget();
        string component = "RemoteLspClient";

        Assert.True(budget.CanExecute(component));

        // Record 3 consecutive failures
        budget.RecordFailure(component);
        budget.RecordFailure(component);
        budget.RecordFailure(component);

        var health = budget.GetHealth(component);
        Assert.Equal(3, health.ConsecutiveFailures);
        Assert.Equal(CircuitBreakerState.Open, health.CircuitState);
        Assert.False(budget.CanExecute(component)); // Circuit Breaker OPEN -> Fails Fast!
    }

    [Fact]
    public void TestBetaTailProbabilityCalculation()
    {
        double tailProb = ComponentErrorTracker.ComputeBetaTailProbability(10, 2, 0.10);
        Assert.True(tailProb >= 0.0 && tailProb <= 1.0);
    }
}
