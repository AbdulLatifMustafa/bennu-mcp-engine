using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Persistence;
using CodexEngine.Session;
using CodexEngine.Sentinel;

namespace CodexEngine.Tests;

public class ComprehensionIntegrationTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly Database _db;
    private readonly WriteBatcher _batcher;
    private readonly TendencyStore _tendencyStore;
    private readonly MarkovBehavior _markov;
    private readonly DebuggingSentinel _sentinel;
    private readonly IgnoreFilter _ignoreFilter;
    private readonly SnapshotManager _snapshotManager;

    public ComprehensionIntegrationTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"codex_test_{Guid.NewGuid():N}.db");
        _db = new Database(_tempDbPath);
        _batcher = new WriteBatcher(_db);
        _ignoreFilter = new IgnoreFilter(Path.GetTempPath());
        _tendencyStore = new TendencyStore(_batcher, _db);
        _markov = new MarkovBehavior(_batcher, _db);
        _sentinel = new DebuggingSentinel();
        _snapshotManager = new SnapshotManager(new CodexConfig { ProjectPath = Path.GetTempPath() }, _tendencyStore, _sentinel);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_tempDbPath)) File.Delete(_tempDbPath);
        }
        catch { }
    }

    [Fact]
    public void Test1_NoiseGate_FiltersLowConfidence()
    {
        // 1. Observe 'prefers_async' 22 times (Confidence >= 20)
        for (int i = 0; i < 22; i++)
        {
            _tendencyStore.Observe("project", "prefers_async", accepted: true);
        }

        // 2. Observe 'prefers_records' 5 times (Confidence < 20)
        for (int i = 0; i < 5; i++)
        {
            _tendencyStore.Observe("project", "prefers_records", accepted: true);
        }

        var profile = _tendencyStore.GetTendencyProfile("project");

        // ASSERT: Noise gate filter (Confidence >= 20) must contain prefers_async but exclude prefers_records
        Assert.Contains("prefers_async", profile.Keys);
        Assert.DoesNotContain("prefers_records", profile.Keys);

        Assert.True(profile["prefers_async"] > 0.8, "Probability should reflect accepted observations");
    }

    [Fact]
    public void Test2_MarkovChain_PredictsNextFileWorkflow()
    {
        // Simulate developer habit: opening Controller -> then Test file
        for (int i = 0; i < 10; i++)
        {
            _markov.RecordTransition("src/Controllers/OrderController.cs", "tests/Controllers/OrderControllerTests.cs");
        }
        // One off noise transition
        _markov.RecordTransition("src/Controllers/OrderController.cs", "src/Models/Order.cs");

        // Predict next file after OrderController.cs
        var predicted = _markov.PredictNext("src/Controllers/OrderController.cs", minConfidence: 0.5);

        Assert.NotNull(predicted);
        Assert.Equal("tests/Controllers/OrderControllerTests.cs", predicted);
    }

    [Fact]
    public void Test3_Sentinel_DetectsAndReportsStruggleSignals()
    {
        var file = "src/Services/PaymentProcessor.cs";

        // Report struggle signal
        _sentinel.ReportStruggle(file, "Oscillation pattern detected A -> B -> A");

        Assert.True(_sentinel.IsStruggling(file));
        
        var struggles = _sentinel.GetStruggles();
        Assert.Single(struggles);
        Assert.Equal(file, struggles[0].FilePath);
        Assert.Contains("Oscillation", struggles[0].Reason);
    }

    [Fact]
    public void Test4_SessionSnapshot_InstantCreation()
    {
        _snapshotManager.UpdateActiveFile("src/Services/PaymentProcessor.cs");
        var snapshot = _snapshotManager.CreateSnapshot();

        Assert.NotNull(snapshot);
        Assert.Equal("src/Services/PaymentProcessor.cs", snapshot.ActiveFile);
        Assert.NotNull(snapshot.FilteredTendencies);
        Assert.NotNull(snapshot.RecentFiles);
    }

    [Fact]
    public void Test5_IgnoreFilter_PreventsProcessingTempFolders()
    {
        Assert.True(_ignoreFilter.ShouldIgnore("c:/project/bin/Debug/net8.0/app.dll"));
        Assert.True(_ignoreFilter.ShouldIgnore("c:/project/obj/project.assets.json"));
        Assert.True(_ignoreFilter.ShouldIgnore("c:/project/node_modules/express/index.js"));
        Assert.True(_ignoreFilter.ShouldIgnore("c:/project/.git/HEAD"));
        Assert.False(_ignoreFilter.ShouldIgnore("c:/project/src/Services/UserService.cs"));
    }
}
