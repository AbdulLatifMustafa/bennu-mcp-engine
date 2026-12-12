using CodexEngine.Core;
using Xunit;

namespace CodexEngine.Tests;

public class IgnoreFilterTests
{
    [Fact]
    public void ShouldIgnore_DefaultIgnoredDirectories_ReturnsTrue()
    {
        string root = Path.Combine(Path.GetTempPath(), $"codex_test_ignore_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var filter = new IgnoreFilter(root);

            Assert.True(filter.ShouldIgnore(Path.Combine(root, "bin", "Debug", "net8.0", "app.dll")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, "obj", "project.assets.json")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, "node_modules", "express", "index.js")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, ".git", "HEAD")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, ".vs", "sln.sqlite")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, "dist", "bundle.js")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, "build", "output.exe")));

            Assert.False(filter.ShouldIgnore(Path.Combine(root, "src", "Core", "Program.cs")));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ShouldIgnore_ParsesGitIgnorePatterns()
    {
        string root = Path.Combine(Path.GetTempPath(), $"codex_test_gitignore_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            string gitIgnoreContent = """
                *.log
                temp/
                !important.log
                """;
            File.WriteAllText(Path.Combine(root, ".gitignore"), gitIgnoreContent);

            var filter = new IgnoreFilter(root);

            Assert.True(filter.ShouldIgnore(Path.Combine(root, "error.log")));
            Assert.True(filter.ShouldIgnore(Path.Combine(root, "temp", "data.txt")));
            Assert.False(filter.ShouldIgnore(Path.Combine(root, "important.log")));
            Assert.False(filter.ShouldIgnore(Path.Combine(root, "src", "App.cs")));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }
}
