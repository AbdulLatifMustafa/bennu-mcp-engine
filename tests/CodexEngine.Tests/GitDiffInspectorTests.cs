using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Watcher;
using LibGit2Sharp;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CodexEngine.Tests;

public class GitDiffInspectorTests
{
    private (string RepoPath, Repository Repo) CreateTempGitRepository()
    {
        string path = Path.Combine(Path.GetTempPath(), "CodexEngineGitTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        Repository.Init(path);
        var repo = new Repository(path);
        repo.Config.Set("user.name", "Test Dev");
        repo.Config.Set("user.email", "testdev@example.com");

        // Initial commit to establish HEAD
        string initFile = Path.Combine(path, "README.md");
        File.WriteAllText(initFile, "# Initial Commit");
        Commands.Stage(repo, "README.md");
        var sig = new Signature("Test Dev", "testdev@example.com", DateTimeOffset.Now);
        repo.Commit("Initial commit", sig, sig);

        return (path, repo);
    }

    private static void CleanupTempRepo(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Silently ignore cleanup errors in temp dir
        }
    }

    [Fact]
    public void InspectStagedChanges_InvalidGitRepo_ReturnsErrorStatus()
    {
        string invalidPath = Path.Combine(Path.GetTempPath(), "NonExistentRepo_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(invalidPath);
        try
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);
            var config = new CodexConfig { ProjectPath = invalidPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(invalidPath);

            Assert.Equal("Not a valid Git repository.", result.FixStatus);
            Assert.Empty(result.Recommendations);
            Assert.Null(result.PreviewDiff);
        }
        finally
        {
            CleanupTempRepo(invalidPath);
        }
    }

    [Fact]
    public void InspectStagedChanges_NoStagedChanges_ReturnsNoIssuesStatus()
    {
        var (repoPath, repo) = CreateTempGitRepository();
        var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);
            var config = new CodexConfig { ProjectPath = repoPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(repoPath);

            Assert.Contains("No issues", result.FixStatus);
            Assert.Empty(result.Recommendations);
            Assert.Null(result.PreviewDiff);
        }
        finally
        {
            repo.Dispose();
            SqliteConnection.ClearAllPools();
            CleanupTempRepo(repoPath);
        }
    }

    [Fact]
    public void InspectStagedChanges_StagedFileMatchingHighConfidenceTendency_GeneratesRecommendationAndPreviewDiff()
    {
        var (repoPath, repo) = CreateTempGitRepository();
        var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);

            string devScope = "testdev@example.com";
            // Observe prefers_record_types 25 times -> Confidence 27 >= 20, Probability 26/27 = 0.96 >= 0.7
            for (int i = 0; i < 25; i++)
            {
                store.Observe(devScope, "prefers_record_types", accepted: true);
            }

            // Create and stage a class file using 'public class'
            string sampleFile = Path.Combine(repoPath, "Models.cs");
            File.WriteAllText(sampleFile, "public class UserModel { public string Name { get; set; } }");
            Commands.Stage(repo, "Models.cs");

            var config = new CodexConfig { ProjectPath = repoPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(repoPath, minConfidenceThreshold: 0.7, applyFix: false);

            Assert.NotEmpty(result.Recommendations);
            Assert.Contains(result.Recommendations, r => r.Dimension == "prefers_record_types");
            Assert.NotNull(result.PreviewDiff);
            Assert.Contains("--- a/Models.cs", result.PreviewDiff);
            Assert.Contains("+public record UserModel", result.PreviewDiff);
            Assert.Contains("Fix previewed", result.FixStatus);

            // Verify file on disk remained unmodified when applyFix is false
            Assert.Contains("public class UserModel", File.ReadAllText(sampleFile));
        }
        finally
        {
            repo.Dispose();
            SqliteConnection.ClearAllPools();
            CleanupTempRepo(repoPath);
        }
    }

    [Fact]
    public void InspectStagedChanges_LowConfidenceTendency_FiltersOutRecommendation()
    {
        var (repoPath, repo) = CreateTempGitRepository();
        var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);

            string devScope = "testdev@example.com";
            // Observe prefers_record_types only 3 times -> Confidence 5 < 20 (Statistical Noise!)
            for (int i = 0; i < 3; i++)
            {
                store.Observe(devScope, "prefers_record_types", accepted: true);
            }

            string sampleFile = Path.Combine(repoPath, "Models.cs");
            File.WriteAllText(sampleFile, "public class UserModel { public string Name { get; set; } }");
            Commands.Stage(repo, "Models.cs");

            var config = new CodexConfig { ProjectPath = repoPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(repoPath, minConfidenceThreshold: 0.7, applyFix: false);

            // Should be filtered out because Confidence < 20
            Assert.DoesNotContain(result.Recommendations, r => r.Dimension == "prefers_record_types");
        }
        finally
        {
            repo.Dispose();
            SqliteConnection.ClearAllPools();
            CleanupTempRepo(repoPath);
        }
    }

    [Fact]
    public void InspectStagedChanges_ApplyFixMode_AppliesFixWhenBuildPasses()
    {
        var (repoPath, repo) = CreateTempGitRepository();
        var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);

            string devScope = "testdev@example.com";
            for (int i = 0; i < 25; i++)
            {
                store.Observe(devScope, "prefers_record_types", accepted: true);
            }

            string sampleFile = Path.Combine(repoPath, "Models.cs");
            string originalContent = "public class UserModel { public string Name { get; set; } }";
            File.WriteAllText(sampleFile, originalContent);
            Commands.Stage(repo, "Models.cs");

            var config = new CodexConfig { ProjectPath = repoPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(repoPath, minConfidenceThreshold: 0.7, applyFix: true);

            Assert.Contains("applied successfully", result.FixStatus);
            string newContent = File.ReadAllText(sampleFile);
            Assert.Contains("public record UserModel", newContent);
        }
        finally
        {
            repo.Dispose();
            SqliteConnection.ClearAllPools();
            CleanupTempRepo(repoPath);
        }
    }

    [Fact]
    public void InspectStagedChanges_ApplyFixMode_AutomaticallyRollsBackWhenBuildFails()
    {
        var (repoPath, repo) = CreateTempGitRepository();
        var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);

            string devScope = "testdev@example.com";
            for (int i = 0; i < 25; i++)
            {
                store.Observe(devScope, "prefers_record_types", accepted: true);
            }

            // Create a file where replacing 'public class' with 'public record' introduces a syntax error
            // E.g., 'public class {' -> replacing with 'public record {' creates invalid C# syntax
            string sampleFile = Path.Combine(repoPath, "InvalidSyntax.cs");
            string originalContent = "public class { invalid_syntax_here }";
            File.WriteAllText(sampleFile, originalContent);
            Commands.Stage(repo, "InvalidSyntax.cs");

            var config = new CodexConfig { ProjectPath = repoPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(repoPath, minConfidenceThreshold: 0.7, applyFix: true);

            Assert.Contains("AUTOMATICALLY ROLLED BACK", result.FixStatus);

            // Verify file was restored to original content
            Assert.Equal(originalContent, File.ReadAllText(sampleFile));
        }
        finally
        {
            repo.Dispose();
            SqliteConnection.ClearAllPools();
            CleanupTempRepo(repoPath);
        }
    }

    [Fact]
    public void InspectStagedChanges_IgnoreFilter_SkipsIgnoredBuildArtifacts()
    {
        var (repoPath, repo) = CreateTempGitRepository();
        var dbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher);

            string devScope = "testdev@example.com";
            for (int i = 0; i < 25; i++)
            {
                store.Observe(devScope, "prefers_record_types", accepted: true);
            }

            // Create file inside bin/ directory
            string binDir = Path.Combine(repoPath, "bin");
            Directory.CreateDirectory(binDir);
            string binFile = Path.Combine(binDir, "GeneratedModel.cs");
            File.WriteAllText(binFile, "public class GeneratedModel { }");
            Commands.Stage(repo, "bin/GeneratedModel.cs");

            var config = new CodexConfig { ProjectPath = repoPath };
            var inspector = new GitDiffInspector(store, config);

            var result = inspector.InspectStagedChanges(repoPath, minConfidenceThreshold: 0.7, applyFix: false);

            // Should skip bin/ directory file entirely due to IgnoreFilter
            Assert.Empty(result.Recommendations);
        }
        finally
        {
            repo.Dispose();
            SqliteConnection.ClearAllPools();
            CleanupTempRepo(repoPath);
        }
    }
}
