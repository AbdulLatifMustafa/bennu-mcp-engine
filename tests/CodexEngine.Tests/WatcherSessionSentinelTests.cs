using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CodexEngine.Tests;

public class WatcherSessionSentinelTests
{
    [Fact]
    public void SessionSnapshotManager_CreateSnapshot_EnforcesConfidenceThreshold()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"codex_test_session_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "test.db");
        try
        {
            var config = new CodexConfig { ProjectPath = tempDir };
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);
            var sentinel = new DebuggingSentinel();
            var manager = new SnapshotManager(config, store, sentinel);

            string scope = CodexConfig.ResolveDeveloperScope(tempDir, config);

            // Add low confidence tendency (< 20)
            for (int i = 0; i < 5; i++)
            {
                store.Observe(scope, "low_confidence_dim", true);
            }

            // Add high confidence tendency (>= 20)
            for (int i = 0; i < 20; i++)
            {
                store.Observe(scope, "high_confidence_dim", true);
            }

            var snapshot = manager.CreateSnapshot();
            Assert.NotNull(snapshot);
            Assert.False(snapshot.FilteredTendencies.ContainsKey("low_confidence_dim"));
            Assert.True(snapshot.FilteredTendencies.ContainsKey("high_confidence_dim"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DebuggingSentinel_Signals_TriggersStruggleDetection()
    {
        var sentinel = new DebuggingSentinel();

        Assert.False(sentinel.IsStruggling("file.cs"));

        sentinel.ReportStruggle("file.cs", "Oscillation pattern detected");
        Assert.True(sentinel.IsStruggling("file.cs"));

        sentinel.ReportStruggle("other.cs", "High edit rate");
        Assert.True(sentinel.IsStruggling("other.cs"));
    }

    [Fact]
    public void FileWatcher_IgnoreFilter_AlwaysRunsFirst()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"codex_test_ignore_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var ignoreFilter = new IgnoreFilter(tempDir);
            Assert.True(ignoreFilter.ShouldIgnore(Path.Combine(tempDir, "bin", "debug", "app.dll")));
            Assert.True(ignoreFilter.ShouldIgnore(Path.Combine(tempDir, ".git", "HEAD")));
            Assert.False(ignoreFilter.ShouldIgnore(Path.Combine(tempDir, "src", "Main.cs")));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
