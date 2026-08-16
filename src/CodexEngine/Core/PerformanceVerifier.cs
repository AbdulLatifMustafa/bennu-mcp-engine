using System;
using System.Diagnostics;
using CodexEngine.Persistence;

namespace CodexEngine.Core;

/// <summary>
/// Layer 19: Performance Latency Verifier.
/// Audits file processing times against a 150ms performance budget.
/// Records timeout indicators into AdaptiveErrorBudget if latency is exceeded.
/// </summary>
public class PerformanceVerifier
{
    internal const double MaxProcessingTimeMs = 150.0;
    private readonly AdaptiveErrorBudget _errorBudget;

    public PerformanceVerifier(AdaptiveErrorBudget? errorBudget = null)
    {
        _errorBudget = errorBudget ?? new AdaptiveErrorBudget();
    }

    public T Audit<T>(string layerName, Func<T> action) where T : class?
    {
        var sw = Stopwatch.StartNew();
        bool success = true;
        try
        {
            return action();
        }
        catch
        {
            success = false;
            throw;
        }
        finally
        {
            sw.Stop();
            double elapsed = sw.Elapsed.TotalMilliseconds;
            MetricsReporter.Record(layerName, elapsed, success);

            EngineLogStream.Log($"[PERFORMANCE AUDIT] Layer '{layerName}' => {elapsed:F1}ms (Budget: {MaxProcessingTimeMs}ms)");

            if (elapsed > MaxProcessingTimeMs)
            {
                var warningException = new TimeoutException($"Analysis latency of {elapsed:F1}ms exceeded the performance budget of {MaxProcessingTimeMs}ms.");
                _errorBudget.RecordFailure($"PerformanceBudgetExceeded:{layerName}", warningException);
            }
        }
    }
}
