using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Layer 21: Resource Optimization and Throttling Integration Tests.
/// Verifies memory pruning under massive symbol loads and CPU core throttling behavior.
/// </summary>
public class ResourceThrottlingTests
{
    [Fact]
    public void RegisterSymbolDeclaration_PrunesMemory_IfCapacityExceeded()
    {
        // Arrange
        var codeGraph = new CodeGraphAnalyzer();

        // Act: Register 20,100 symbols (exceeding MaxSymbolDeclarations = 20,000)
        for (int i = 0; i < 20100; i++)
        {
            codeGraph.RegisterSymbolDeclaration($"symbol_{i}", "App.cs");
        }

        // Assert: It should prune excess entries to ensure size bounds
        // Since we registered 20100 and it prunes 100 on reaching 20000,
        // the final count must be exactly 20000.
        // This guarantees that memory does not grow unbounded!
        Assert.Equal(20000, codeGraph.DeclarationsCount);
    }

    [Fact]
    public async Task ParallelismThrottler_EnforcesMaxParallelCapacity()
    {
        // Act & Assert
        int capacity = ParallelismThrottler.ThrottlingCapacity;
        Assert.True(capacity >= 1, "Throttling capacity must be at least 1.");

        int activeThreads = 0;
        int maxObservedConcurrent = 0;
        object lockObj = new();

        var tasks = Enumerable.Range(0, 10).Select(_ => Task.Run(() =>
        {
            return ParallelismThrottler.ExecuteThrottled(() =>
            {
                lock (lockObj)
                {
                    activeThreads++;
                    maxObservedConcurrent = Math.Max(maxObservedConcurrent, activeThreads);
                }

                // Simulate some work
                Thread.Sleep(50);

                lock (lockObj)
                {
                    activeThreads--;
                }
                return true;
            });
        })).ToArray();

        await Task.WhenAll(tasks);

        // Verify that observed concurrency never exceeded the throttled capacity
        Assert.True(maxObservedConcurrent <= capacity, $"Concurrency spiked to {maxObservedConcurrent} but allowed limit was {capacity}");
    }
}
