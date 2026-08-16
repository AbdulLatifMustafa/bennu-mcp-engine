using System;
using System.Threading;
using System.Threading.Tasks;

namespace CodexEngine.Core;

public static class RetryHelper
{
    public static async Task<T> RetryAsync<T>(Func<Task<T>> action, int maxRetries = 3, TimeSpan? baseDelay = null, CancellationToken ct = default)
    {
        baseDelay ??= TimeSpan.FromMilliseconds(200);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await action().ConfigureAwait(false);
            }
            catch (Exception ex) when (attempt <= maxRetries && !ct.IsCancellationRequested)
            {
                EngineLogStream.Log($"[RETRY] Attempt {attempt}/{maxRetries} failed: {ex.Message}. Retrying in {baseDelay.Value.TotalMilliseconds * attempt}ms...");
                await Task.Delay((int)(baseDelay.Value.TotalMilliseconds * attempt), ct).ConfigureAwait(false);
            }
        }
    }
}
