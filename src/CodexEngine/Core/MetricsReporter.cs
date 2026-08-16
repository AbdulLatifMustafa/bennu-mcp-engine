using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;

namespace CodexEngine.Core;

public static class MetricsReporter
{
    private static readonly ConcurrentDictionary<string, MetricsEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public static void Record(string layer, double latencyMs, bool success)
    {
        var entry = _entries.GetOrAdd(layer, _ => new MetricsEntry());
        lock (entry)
        {
            entry.TotalCalls++;
            entry.TotalLatencyMs += latencyMs;
            entry.MaxLatencyMs = Math.Max(entry.MaxLatencyMs, latencyMs);
            if (!success) entry.Failures++;
        }
    }

    public static string GenerateReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Bennu Metrics Report ===");
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        var sorted = _entries.OrderByDescending(e => e.Value.TotalCalls).ToList();
        foreach (var (layer, entry) in sorted)
        {
            double avg = entry.TotalCalls > 0 ? entry.TotalLatencyMs / entry.TotalCalls : 0;
            double failRate = entry.TotalCalls > 0 ? (double)entry.Failures / entry.TotalCalls * 100 : 0;
            sb.AppendLine($"  {layer,-35} Calls: {entry.TotalCalls,5}  Avg: {avg,7:F1}ms  Max: {entry.MaxLatencyMs,7:F1}ms  Fail: {failRate,5:F1}%");
        }

        return sb.ToString();
    }

    private sealed class MetricsEntry
    {
        public long TotalCalls;
        public double TotalLatencyMs;
        public double MaxLatencyMs;
        public long Failures;
    }
}
