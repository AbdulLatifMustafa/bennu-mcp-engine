using CodexEngine.Sentinel;
using Xunit;

namespace CodexEngine.Tests;

public class DebuggingSentinelTests
{
    [Fact]
    public void ReportStruggle_AndIsStruggling_TracksStruggleSignals()
    {
        var sentinel = new DebuggingSentinel();

        Assert.False(sentinel.IsStruggling("FileA.cs"));

        sentinel.ReportStruggle("FileA.cs", "Repeated edit rejection");
        Assert.True(sentinel.IsStruggling("FileA.cs"));
        Assert.False(sentinel.IsStruggling("FileB.cs"));

        var struggles = sentinel.GetStruggles();
        Assert.Single(struggles);
        Assert.Equal("FileA.cs", struggles[0].FilePath);
        Assert.Equal("Repeated edit rejection", struggles[0].Reason);
    }

    [Fact]
    public void ClearStruggles_RemovesRecordedStruggles()
    {
        var sentinel = new DebuggingSentinel();

        sentinel.ReportStruggle("FileA.cs", "Syntax error loop");
        sentinel.ReportStruggle("FileB.cs", "Test failure loop");

        Assert.Equal(2, sentinel.GetStruggles().Count);

        sentinel.ClearStruggles("FileA.cs");
        Assert.False(sentinel.IsStruggling("FileA.cs"));
        Assert.True(sentinel.IsStruggling("FileB.cs"));

        sentinel.ClearStruggles();
        Assert.Empty(sentinel.GetStruggles());
    }
}
