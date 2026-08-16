using System;
using System.Threading;
using System.Threading.Tasks;
using CodexEngine.Persistence;
using Microsoft.Extensions.Hosting;

namespace CodexEngine.Core;

public sealed class MemoryPressureMonitor : BackgroundService
{
    private const long HighPressureBytes = 500 * 1024 * 1024;
    private const long CriticalPressureBytes = 800 * 1024 * 1024;

    private readonly LocalVectorSemanticCache _vectorCache;

    public MemoryPressureMonitor(LocalVectorSemanticCache vectorCache)
    {
        _vectorCache = vectorCache;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken).ConfigureAwait(false);
            var current = GC.GetTotalMemory(false);

            if (current > CriticalPressureBytes)
            {
                EngineLogStream.Log($"[MEMORY CRITICAL] {current / 1024 / 1024}MB — clearing vector cache + GC collect.");
                _vectorCache.Clear();
                GC.Collect();
            }
            else if (current > HighPressureBytes)
            {
                EngineLogStream.Log($"[MEMORY WARNING] {current / 1024 / 1024}MB — clearing vector cache.");
                _vectorCache.Clear();
            }
        }
    }
}
