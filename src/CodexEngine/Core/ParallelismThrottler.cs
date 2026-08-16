using System;
using System.Threading;

namespace CodexEngine.Core;

/// <summary>
/// Layer 21: Parallelism Throttling Manager.
/// Limits the degree of concurrent file analyses to prevent CPU core spikes.
/// Throttles parallel threads to (ProcessorCount / 2), keeping CPU free for the IDE.
/// </summary>
public static class ParallelismThrottler
{
    private static readonly int MaxParallelTasks = Math.Max(1, Environment.ProcessorCount / 2);
    private static readonly SemaphoreSlim Semaphore = new(MaxParallelTasks, MaxParallelTasks);

    public static int ThrottlingCapacity => MaxParallelTasks;

    /// <summary>
    /// Executes a synchronous action wrapped in a CPU core throttling semaphore.
    /// </summary>
    public static T ExecuteThrottled<T>(Func<T> action)
    {
        Semaphore.Wait();
        try
        {
            return action();
        }
        finally
        {
            Semaphore.Release();
        }
    }
}
