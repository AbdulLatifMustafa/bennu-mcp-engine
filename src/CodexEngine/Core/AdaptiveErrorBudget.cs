using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Core;

/// <summary>
/// State of the Circuit Breaker for a component.
/// </summary>
public enum CircuitBreakerState
{
    Closed,
    Open,
    HalfOpen
}

/// <summary>
/// Status report for a component's adaptive error budget and health metrics.
/// </summary>
public record ComponentHealthRecord(
    string ComponentName,
    double Alpha,
    double Beta,
    double ErrorRate,
    double Confidence,
    int ConsecutiveFailures,
    CircuitBreakerState CircuitState,
    bool WarningTriggered,
    bool QuarantineTriggered,
    double IncompleteBetaTailProbability
);

/// <summary>
/// Manages Beta-Binomial error rates, adaptive error budgets, and circuit breakers for system components.
/// Design rationale: Replaces silent catches with statistical Beta-Binomial error tracking and automated circuit breaking.
/// </summary>
public class AdaptiveErrorBudget
{
    private readonly ConcurrentDictionary<string, ComponentErrorTracker> _trackers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Records a success for a component operation.
    /// </summary>
    public void RecordSuccess(string componentName)
    {
        var tracker = GetOrCreateTracker(componentName);
        tracker.RecordSuccess();
    }

    /// <summary>
    /// Records a failure for a component operation and returns the updated health record.
    /// </summary>
    public ComponentHealthRecord RecordFailure(string componentName, Exception? exception = null)
    {
        var tracker = GetOrCreateTracker(componentName);
        return tracker.RecordFailure(exception);
    }

    /// <summary>
    /// Checks if a component can execute (returns false if Circuit Breaker is OPEN).
    /// </summary>
    public bool CanExecute(string componentName)
    {
        var tracker = GetOrCreateTracker(componentName);
        return tracker.CanExecute();
    }

    /// <summary>
    /// Retrieves health record for a component.
    /// </summary>
    public ComponentHealthRecord GetHealth(string componentName)
    {
        var tracker = GetOrCreateTracker(componentName);
        return tracker.GetHealthRecord();
    }

    /// <summary>
    /// Returns health records for all tracked components.
    /// </summary>
    public IReadOnlyList<ComponentHealthRecord> GetAllHealthRecords()
    {
        return _trackers.Values.Select(t => t.GetHealthRecord()).ToList();
    }

    private ComponentErrorTracker GetOrCreateTracker(string componentName)
    {
        string key = string.IsNullOrWhiteSpace(componentName) ? "Default" : componentName.Trim();
        return _trackers.GetOrAdd(key, k => new ComponentErrorTracker(k));
    }
}

/// <summary>
/// Tracks Beta-Binomial error prior, consecutive failures, and circuit breaker state for a single component.
/// </summary>
public class ComponentErrorTracker
{
    private readonly object _lock = new();
    public string ComponentName { get; }
    public double Alpha { get; private set; } = 1.0; // Successes prior
    public double Beta { get; private set; } = 1.0;  // Failures prior
    public int ConsecutiveFailures { get; private set; } = 0;
    public CircuitBreakerState CircuitState { get; private set; } = CircuitBreakerState.Closed;
    private DateTime _lastStateChange = DateTime.UtcNow;
    private readonly TimeSpan _openCooldown = TimeSpan.FromSeconds(30);

    public ComponentErrorTracker(string componentName)
    {
        ComponentName = componentName;
    }

    public void RecordSuccess()
    {
        lock (_lock)
        {
            Alpha += 1.0;
            ConsecutiveFailures = 0;

            if (CircuitState == CircuitBreakerState.HalfOpen)
            {
                CircuitState = CircuitBreakerState.Closed;
                _lastStateChange = DateTime.UtcNow;
            }
        }
    }

    public ComponentHealthRecord RecordFailure(Exception? exception = null)
    {
        lock (_lock)
        {
            Beta += 1.0;
            ConsecutiveFailures++;

            if (ConsecutiveFailures >= 3 && CircuitState != CircuitBreakerState.Open)
            {
                // R3 Rule: consecutive_failures > 3 -> Circuit Breaker OPEN
                CircuitState = CircuitBreakerState.Open;
                _lastStateChange = DateTime.UtcNow;
            }

            return GetHealthRecordUnsafe();
        }
    }

    public bool CanExecute()
    {
        lock (_lock)
        {
            if (CircuitState == CircuitBreakerState.Closed)
            {
                return true;
            }

            if (CircuitState == CircuitBreakerState.Open)
            {
                if (DateTime.UtcNow - _lastStateChange >= _openCooldown)
                {
                    // Transition to HalfOpen for trial retry
                    CircuitState = CircuitBreakerState.HalfOpen;
                    _lastStateChange = DateTime.UtcNow;
                    return true;
                }
                return false;
            }

            return true; // HalfOpen allows 1 trial execution
        }
    }

    public ComponentHealthRecord GetHealthRecord()
    {
        lock (_lock)
        {
            return GetHealthRecordUnsafe();
        }
    }

    private ComponentHealthRecord GetHealthRecordUnsafe()
    {
        double confidence = Alpha + Beta;
        double errorRate = Beta / confidence;

        // R1 Rule: Confidence > 20 AND ErrorRate > 0.1 -> Warning
        bool warningTriggered = confidence > 20 && errorRate > 0.10;

        // R2 Rule: Confidence > 50 AND ErrorRate > 0.3 -> Quarantine
        bool quarantineTriggered = confidence > 50 && errorRate > 0.30;

        // Incomplete Beta Tail Probability P(Error > 0.10) using Beta CDF approximation
        double tailProbability = ComputeBetaTailProbability(Alpha, Beta, 0.10);

        return new ComponentHealthRecord(
            ComponentName: ComponentName,
            Alpha: Alpha,
            Beta: Beta,
            ErrorRate: errorRate,
            Confidence: confidence,
            ConsecutiveFailures: ConsecutiveFailures,
            CircuitState: CircuitState,
            WarningTriggered: warningTriggered,
            QuarantineTriggered: quarantineTriggered,
            IncompleteBetaTailProbability: tailProbability
        );
    }

    /// <summary>
    /// Computes incomplete Beta tail probability P(X > threshold) = 1 - I_threshold(alpha, beta).
    /// </summary>
    public static double ComputeBetaTailProbability(double a, double b, double threshold)
    {
        if (threshold <= 0) return 1.0;
        if (threshold >= 1) return 0.0;

        // Numerical approximation for Beta Cumulative Distribution Function
        double mean = a / (a + b);
        double variance = (a * b) / (Math.Pow(a + b, 2) * (a + b + 1.0));
        double stdDev = Math.Sqrt(Math.Max(1e-9, variance));

        if (stdDev <= 0) return mean > threshold ? 1.0 : 0.0;

        double z = (threshold - mean) / stdDev;
        // Standard normal CDF approximation (Abramowitz & Stegun)
        double cdf = 0.5 * (1.0 + Erf(z / Math.Sqrt(2.0)));
        double tail = 1.0 - cdf;
        return Math.Clamp(tail, 0.0, 1.0);
    }

    private static double Erf(double x)
    {
        // Error function approximation
        double sign = x < 0 ? -1.0 : 1.0;
        x = Math.Abs(x);
        double a1 = 0.254829592;
        double a2 = -0.284496736;
        double a3 = 1.421413741;
        double a4 = -1.453152027;
        double a5 = 1.061405429;
        double p = 0.3275911;

        double t = 1.0 / (1.0 + p * x);
        double y = 1.0 - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Math.Exp(-x * x);
        return sign * y;
    }
}
