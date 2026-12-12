using System.Text.Json;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CodexEngine.Tests;

public class AdvancedSentinelTests
{
    [Fact]
    public void RapidFileSwitching_TriggersSignal_WhenMoreThanFourDistinctFilesSwitchedWithinSixtySeconds()
    {
        var sentinel = new DebuggingSentinel();
        var now = DateTime.UtcNow;

        sentinel.RecordFileAccess("File1.cs", now);
        sentinel.RecordFileAccess("File2.cs", now);
        sentinel.RecordFileAccess("File3.cs", now);
        sentinel.RecordFileAccess("File4.cs", now);
        Assert.DoesNotContain(sentinel.GetStruggles(), s => s.Reason.Equals("RapidFileSwitching", StringComparison.OrdinalIgnoreCase));

        sentinel.RecordFileAccess("File5.cs", now);
        Assert.Contains(sentinel.GetStruggles(), s => s.Reason.Equals("RapidFileSwitching", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RepeatedReopen_TriggersSignal_WhenSameFileOpenedMoreThanThreeTimesWithinThreeMinutes()
    {
        var sentinel = new DebuggingSentinel();
        var now = DateTime.UtcNow;

        for (int i = 0; i < 3; i++)
        {
            sentinel.RecordFileAccess("Target.cs", now);
        }
        Assert.DoesNotContain(sentinel.GetStruggles(), s => s.Reason.Equals("RepeatedReopen", StringComparison.OrdinalIgnoreCase));

        sentinel.RecordFileAccess("Target.cs", now);
        Assert.Contains(sentinel.GetStruggles(), s => s.Reason.Equals("RepeatedReopen", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DocsWikiVisits_TriggersSignal_WhenMarkdownOrDocsOrWikiFileOpened()
    {
        var sentinel = new DebuggingSentinel();
        var now = DateTime.UtcNow;

        sentinel.RecordFileAccess("src/Main.cs", now);
        Assert.DoesNotContain(sentinel.GetStruggles(), s => s.Reason.Equals("DocsWikiVisits", StringComparison.OrdinalIgnoreCase));

        sentinel.RecordFileAccess("README.md", now);
        sentinel.RecordFileAccess("docs/architecture.txt", now);
        sentinel.RecordFileAccess("wiki/setup.md", now);

        var struggles = sentinel.GetStruggles();
        Assert.Contains(struggles, s => s.FilePath.Equals("README.md", StringComparison.OrdinalIgnoreCase) && s.Reason.Equals("DocsWikiVisits"));
        Assert.Contains(struggles, s => s.FilePath.Equals("docs/architecture.txt", StringComparison.OrdinalIgnoreCase) && s.Reason.Equals("DocsWikiVisits"));
        Assert.Contains(struggles, s => s.FilePath.Equals("wiki/setup.md", StringComparison.OrdinalIgnoreCase) && s.Reason.Equals("DocsWikiVisits"));
    }

    [Fact]
    public void RapidUndoRedo_TriggersSignal_WhenHashOscillatesWithinTwoMinutes()
    {
        var sentinel = new DebuggingSentinel();
        var now = DateTime.UtcNow;

        sentinel.RecordFileEdit("Component.cs", "hash_a", now);
        sentinel.RecordFileEdit("Component.cs", "hash_b", now.AddSeconds(5));
        Assert.DoesNotContain(sentinel.GetStruggles(), s => s.Reason.Equals("RapidUndoRedo", StringComparison.OrdinalIgnoreCase));

        // Oscillation back to hash_a (A -> B -> A)
        sentinel.RecordFileEdit("Component.cs", "hash_a", now.AddSeconds(10));
        Assert.Contains(sentinel.GetStruggles(), s => s.Reason.Equals("RapidUndoRedo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ThresholdConfiguration_ReadsCustomThresholdsFromCodexJson()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"codex_sentinel_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string json = """
            {
              "sentinel": {
                "rapidFileSwitchingThreshold": 2
              }
            }
            """;
            File.WriteAllText(Path.Combine(tempDir, "codex.json"), json);

            var config = new CodexConfig { ProjectPath = tempDir };
            var sentinel = new DebuggingSentinel(config);
            var now = DateTime.UtcNow;

            sentinel.RecordFileAccess("A.cs", now);
            sentinel.RecordFileAccess("B.cs", now);
            Assert.DoesNotContain(sentinel.GetStruggles(), s => s.Reason.Equals("RapidFileSwitching", StringComparison.OrdinalIgnoreCase));

            // With threshold = 2, opening 3rd distinct file triggers RapidFileSwitching
            sentinel.RecordFileAccess("C.cs", now);
            Assert.Contains(sentinel.GetStruggles(), s => s.Reason.Equals("RapidFileSwitching", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ClampedStruggleIntensity_CalculatesCorrectlyWithClampedDenominator()
    {
        var sentinel = new DebuggingSentinel();
        var now = DateTime.UtcNow;

        // Session duration of 2 minutes (less than minimum 5 minutes)
        sentinel.SetSessionStartTime(now.AddMinutes(-2));

        sentinel.ReportStruggle("A.cs", "Signal1", now);
        sentinel.ReportStruggle("B.cs", "Signal2", now);
        sentinel.ReportStruggle("C.cs", "Signal3", now);

        var metric = sentinel.GetStruggleIntensityMetric(now);

        Assert.Equal(2.0, metric.SessionMinutes, precision: 1);
        // Active signals count = 3. Clamped denominator = max(5.0, 2.0) = 5.0. Intensity = 3 / 5.0 = 0.6.
        Assert.Equal(0.6, metric.StruggleIntensity, precision: 2);
        Assert.True(metric.IsHighStruggle);
        Assert.Equal(3, metric.ActiveSignals.Count);
    }

    [Fact]
    public void ClampedStruggleIntensity_ClampsMaximumIntensityToOne()
    {
        var sentinel = new DebuggingSentinel();
        var now = DateTime.UtcNow;

        sentinel.SetSessionStartTime(now.AddMinutes(-5));

        for (int i = 0; i < 10; i++)
        {
            sentinel.ReportStruggle($"File{i}.cs", $"Reason{i}", now);
        }

        var metric = sentinel.GetStruggleIntensityMetric(now);

        Assert.Equal(1.0, metric.StruggleIntensity);
        Assert.True(metric.IsHighStruggle);
    }

    [Fact]
    public void ActiveStreakResource_ReturnsJsonWithRequiredFields()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"codex_mcp_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "test.db");
        try
        {
            var config = new CodexConfig { ProjectPath = tempDir };
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);
            var sentinel = new DebuggingSentinel(config);

            sentinel.ReportStruggle("App.cs", "RapidFileSwitching");

            var resources = new CodexMcpResources(store, sentinel, config);
            string json = resources.GetActiveStruggleStreak();

            Assert.False(string.IsNullOrWhiteSpace(json));

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            Assert.True(root.TryGetProperty("ActiveSignals", out var activeSignalsProp));
            Assert.True(root.TryGetProperty("SessionMinutes", out var sessionMinutesProp));
            Assert.True(root.TryGetProperty("StruggleIntensity", out var intensityProp));
            Assert.True(root.TryGetProperty("IsHighStruggle", out var isHighProp));

            Assert.Equal(JsonValueKind.Array, activeSignalsProp.ValueKind);
            Assert.Equal(1, activeSignalsProp.GetArrayLength());
            Assert.Equal("RapidFileSwitching", activeSignalsProp[0].GetString());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
