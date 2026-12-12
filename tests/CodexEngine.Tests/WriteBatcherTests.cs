using CodexEngine.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace CodexEngine.Tests;

public class WriteBatcherTests
{
    [Fact]
    public async Task WriteBatcher_FlushesOperationsToDatabase()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"codex_test_batcher_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);

            batcher.Enqueue(new UpsertTendencyOp("dev_scope", "tabs_vs_spaces", 15.0, 5.0, DateTime.UtcNow));
            batcher.Enqueue(new RecordTransitionOp("FileA.cs", "FileB.cs"));
            batcher.Enqueue(new RecordGitSessionOp("dev@example.com", DateTime.UtcNow.AddHours(-1), DateTime.UtcNow));

            await batcher.FlushAsync();

            using var conn = db.CreateConnection();
            conn.Open();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT alpha, beta FROM tendencies WHERE scope = 'dev_scope' AND dimension = 'tabs_vs_spaces';";
                using var reader = cmd.ExecuteReader();
                Assert.True(reader.Read());
                Assert.Equal(15.0, reader.GetDouble(0));
                Assert.Equal(5.0, reader.GetDouble(1));
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT transition_count FROM markov_transitions WHERE from_file = 'FileA.cs' AND to_file = 'FileB.cs';";
                using var reader = cmd.ExecuteReader();
                Assert.True(reader.Read());
                Assert.Equal(1, reader.GetInt32(0));
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT developer FROM git_sessions WHERE developer = 'dev@example.com';";
                using var reader = cmd.ExecuteReader();
                Assert.True(reader.Read());
                Assert.Equal("dev@example.com", reader.GetString(0));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
        }
    }

    [Fact]
    public async Task TestWriteBatcher_ChannelBoundBackpressure()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"codex_test_backpressure_{Guid.NewGuid():N}.db");
        string fallbackLogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "failed_db_writes.log");

        try
        {
            if (File.Exists(fallbackLogPath)) File.Delete(fallbackLogPath);

            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);

            // 1. Fill the bounded channel up to 1000 items
            for (int i = 0; i < 1000; i++)
            {
                batcher.Enqueue(new RecordTransitionOp($"A_{i}.cs", $"B_{i}.cs"));
            }

            // 2. Enqueue the 1001st item (this should fail TryWrite and go to emergency log)
            var emergencyOp = new RecordTransitionOp("EmergencyFromFile.cs", "EmergencyToFile.cs");
            batcher.Enqueue(emergencyOp);

            // 3. Verify that the emergency log file exists and contains the item
            Assert.True(File.Exists(fallbackLogPath));
            string logContent = await File.ReadAllTextAsync(fallbackLogPath);
            Assert.Contains("[QUEUE_FULL]", logContent);
            Assert.Contains("EmergencyFromFile.cs", logContent);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch { }
            try { if (File.Exists(fallbackLogPath)) File.Delete(fallbackLogPath); } catch { }
        }
    }
}
