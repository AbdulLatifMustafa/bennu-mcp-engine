using CodexEngine.Learning;
using CodexEngine.Persistence;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CodexEngine.Tests;

public class MarkovBehaviorTests
{
    [Fact]
    public void RecordTransition_AndPredictNext_RespectsConfidenceThreshold()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"codex_test_markov_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var markov = new MarkovBehavior(batcher);

            // Record 8 transitions A -> B, 2 transitions A -> C
            for (int i = 0; i < 8; i++)
            {
                markov.RecordTransition("FileA.cs", "FileB.cs");
            }
            for (int i = 0; i < 2; i++)
            {
                markov.RecordTransition("FileA.cs", "FileC.cs");
            }

            // P(FileB | FileA) = 8/10 = 0.8 >= 0.4 -> Predicts FileB.cs
            string? predHigh = markov.PredictNext("FileA.cs", minConfidence: 0.4);
            Assert.Equal("FileB.cs", predHigh);

            // minConfidence = 0.9 > 0.8 -> Returns null
            string? predTooHigh = markov.PredictNext("FileA.cs", minConfidence: 0.9);
            Assert.Null(predTooHigh);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
        }
    }

    [Fact]
    public void PredictNext_UnknownFile_ReturnsNull()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"codex_test_markov_unk_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var markov = new MarkovBehavior(batcher);

            string? pred = markov.PredictNext("NonExistentFile.cs");
            Assert.Null(pred);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
        }
    }
}
