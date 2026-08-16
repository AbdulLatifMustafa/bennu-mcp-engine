using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

/// <summary>
/// Captures a single observation of actual runtime execution — what was called,
/// whether it succeeded, and where the observation came from.
/// </summary>
public record RuntimeObservation(
    string FilePath,
    string CalleeName,
    bool WasInvoked,
    bool ReturnedSuccess,
    string ObservationSource, // "MCP_TOOL" | "PIPELINE_EXECUTION" | "TEST_HARNESS"
    DateTime ObservedAt
)
{
    public RuntimeObservation(
        string filePath,
        string calleeName,
        bool wasInvoked,
        bool returnedSuccess,
        string observationSource)
        : this(filePath, calleeName, wasInvoked, returnedSuccess, observationSource, DateTime.UtcNow) { }
}

/// <summary>
/// Thread-safe store of runtime observations keyed by file path.
/// Cleared on file invalidation to prevent stale runtime evidence.
/// </summary>
public class RuntimeObservationStore
{
    private readonly ConcurrentDictionary<string, List<RuntimeObservation>> _store =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly object _writeLock = new();

    public void Record(RuntimeObservation observation)
    {
        if (observation == null) return;

        CodexEngine.Audit.FullSystemConnectivityAuditor.TrackInvocation("RuntimeObservationStore");
        lock (_writeLock)
        {
            if (!_store.TryGetValue(observation.FilePath, out var list))
            {
                list = new List<RuntimeObservation>();
                _store[observation.FilePath] = list;
            }
            list.Add(observation);
        }
    }

    public IReadOnlyList<RuntimeObservation> GetObservationsFor(string filePath)
    {
        if (_store.TryGetValue(filePath, out var list))
            return list.AsReadOnly();
        return Array.Empty<RuntimeObservation>();
    }

    public void Clear(string filePath)
    {
        _store.TryRemove(filePath, out _);
    }

    public IReadOnlyDictionary<string, List<RuntimeObservation>> GetAll() => _store;
}
