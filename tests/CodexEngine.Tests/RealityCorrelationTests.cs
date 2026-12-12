using System;
using System.Linq;
using System.Text.Json;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Integration tests for Layer 14: Runtime Reality Correlation.
/// Verifies that static cognitive verdicts are correctly correlated with
/// actual runtime execution observations to produce final CONFIRMED/CONTRADICTED verdicts.
/// </summary>
public class RealityCorrelationTests
{
    private readonly EngineeringCognitiveCore _core = new();
    private readonly string _filePath = "/test/correlation_service.py";

    [Fact]
    public void StaticProbable_PlusRuntimeSuccess_ProducesConfirmed()
    {
        // Arrange: Analyze code where Main() calls Helper() which exists
        string code = @"
def Main():
    Helper()

def Helper():
    pass
";
        var staticVerdict = _core.AnalyzeCode("python", _filePath, code);
        Assert.NotNull(staticVerdict);
        Assert.NotEmpty(staticVerdict.Claims);
        Assert.Equal("PROBABLE", staticVerdict.StaticEvidenceStatus);

        // Act: Record that Helper was actually invoked and succeeded at runtime
        _core.ObservationStore.Record(new RuntimeObservation(
            filePath: _filePath,
            calleeName: "Helper",
            wasInvoked: true,
            returnedSuccess: true,
            observationSource: "TEST_HARNESS"));

        var correlated = _core.CorrelateWithRuntime(_filePath, staticVerdict);

        // Assert: Static PROBABLE + Runtime success = CONFIRMED
        Assert.NotNull(correlated);
        Assert.Equal("CONFIRMED", correlated.FinalStatus);
        Assert.Equal("FULL_MATCH", correlated.CrossLayerCorrelationStatus);
        Assert.Equal("OBSERVED_SUCCESS", correlated.RuntimeEvidenceStatus);
        Assert.True(correlated.ConfirmedCount > 0);

        // Assert: FinalStatus back-propagated to the static verdict object
        Assert.Equal("CONFIRMED", staticVerdict.FinalStatus);
        Assert.Equal("OBSERVED_SUCCESS", staticVerdict.RuntimeEvidenceStatus);
        Assert.Equal("FULL_MATCH", staticVerdict.CrossLayerCorrelationStatus);
    }

    [Fact]
    public void StaticUnproven_PlusNoRuntimeData_RemainsUnproven()
    {
        // Arrange: Analyze code where Main() calls UnknownFunction() — no declaration
        string code = @"
def Main():
    UnknownFunction()
";
        var staticVerdict = _core.AnalyzeCode("python", _filePath + "_unknown", code);
        Assert.NotNull(staticVerdict);

        // Verify the claim is UNPROVEN (no declaration for UnknownFunction)
        var unprovenClaim = staticVerdict.Claims.FirstOrDefault(c => c.Status == "UNPROVEN");
        Assert.NotNull(unprovenClaim);

        // Act: No runtime observations — UnknownFunction was never invoked
        var correlated = _core.CorrelateWithRuntime(_filePath + "_unknown", staticVerdict);

        // Assert: UNPROVEN + no runtime data = UNPROVEN (consistent)
        Assert.Equal("UNPROVEN", correlated.FinalStatus);
        Assert.Equal("NO_DATA", correlated.CrossLayerCorrelationStatus);
        Assert.Equal("NO_RUNTIME_DATA", correlated.RuntimeEvidenceStatus);
    }

    [Fact]
    public void StaticUnproven_PlusRuntimeSuccess_ElevatedToProbable()
    {
        // Arrange: Analyze code where Main() calls UnknownFunction()
        string code = @"
def Main():
    UnknownFunction()
";
        var staticVerdict = _core.AnalyzeCode("python", _filePath + "_surprise", code);

        // Act: Surprise — UnknownFunction was actually called and succeeded at runtime
        _core.ObservationStore.Record(new RuntimeObservation(
            filePath: _filePath + "_surprise",
            calleeName: "UnknownFunction",
            wasInvoked: true,
            returnedSuccess: true,
            observationSource: "TEST_HARNESS"));

        var correlated = _core.CorrelateWithRuntime(_filePath + "_surprise", staticVerdict);

        // Assert: UNPROVEN + runtime success = PROBABLE (surprise match elevates the verdict)
        Assert.Equal("PROBABLE", correlated.FinalStatus);
        Assert.Equal("PARTIAL_MATCH", correlated.CrossLayerCorrelationStatus);

        var surpriseClaim = correlated.CorrelatedClaims.FirstOrDefault(c => c.CorrelationResult == "SURPRISE_MATCH");
        Assert.NotNull(surpriseClaim);
        Assert.True(surpriseClaim.FinalConfidence > 0.0);
    }

    [Fact]
    public void CorrelatedVerdicts_ExposedViaProperty_MatchKnowledgeGraph()
    {
        // Arrange
        string code = @"
def Process():
    Execute()

def Execute():
    pass
";
        string path = _filePath + "_expose";
        var staticVerdict = _core.AnalyzeCode("python", path, code);

        _core.ObservationStore.Record(new RuntimeObservation(
            filePath: path,
            calleeName: "Execute",
            wasInvoked: true,
            returnedSuccess: true,
            observationSource: "TEST_HARNESS"));

        _core.CorrelateWithRuntime(path, staticVerdict);

        // Assert: The CorrelatedVerdicts property contains the result
        var allCorrelated = _core.CorrelatedVerdicts;
        Assert.NotEmpty(allCorrelated);

        var found = allCorrelated.FirstOrDefault(v => v.FilePath == path);
        Assert.NotNull(found);
        Assert.Equal("CONFIRMED", found.FinalStatus);
    }

    [Fact]
    public void MutationAfterCorrelation_ClearsOldObservationsAndVerdicts()
    {
        // Arrange: Version A
        string path = _filePath + "_mutation_layer14";
        string codeA = @"
def Main():
    OldHelper()

def OldHelper():
    pass
";
        var verdictA = _core.AnalyzeCode("python", path, codeA);
        _core.ObservationStore.Record(new RuntimeObservation(
            path, "OldHelper", true, true, "TEST_HARNESS"));
        var correlatedA = _core.CorrelateWithRuntime(path, verdictA);
        Assert.Equal("CONFIRMED", correlatedA.FinalStatus);

        // Act: Version B mutation (AnalyzeCode calls InvalidateFile internally)
        string codeB = @"
def Main():
    NewFunction()
";
        var verdictB = _core.AnalyzeCode("python", path, codeB);

        // Assert: Observations for the old file path are cleared
        var obsAfterMutation = _core.ObservationStore.GetObservationsFor(path);
        Assert.Empty(obsAfterMutation);

        // Assert: Old correlated verdicts for this path are cleared
        var allCorrelated = _core.CorrelatedVerdicts;
        var oldVerdicts = allCorrelated.Where(v => v.FilePath == path).ToList();
        Assert.Empty(oldVerdicts);

        // Assert: New claims reflect the mutation
        Assert.Contains(verdictB.Claims, c => c.Claim.Contains("NewFunction"));
        Assert.DoesNotContain(verdictB.Claims, c => c.Claim.Contains("OldHelper"));
    }

    [Fact]
    public void FullCorrelationLoop_McpResourceSerializesCorrectly()
    {
        // Arrange
        string path = _filePath + "_mcp_corr";
        string code = @"
def Api():
    Database()

def Database():
    pass
";
        var verdict = _core.AnalyzeCode("python", path, code);
        _core.ObservationStore.Record(new RuntimeObservation(
            path, "Database", true, true, "TEST_HARNESS"));
        _core.CorrelateWithRuntime(path, verdict);

        // Simulate what CodexMcpResources.GetCorrelatedVerdicts() would return
        var correlated = _core.CorrelatedVerdicts;
        var data = new
        {
            CorrelatedCount = correlated.Count,
            CorrelatedVerdicts = correlated,
            Summary = new
            {
                Confirmed = correlated.Count(v => v.FinalStatus == "CONFIRMED"),
                Probable = correlated.Count(v => v.FinalStatus == "PROBABLE"),
                Contradicted = correlated.Count(v => v.FinalStatus == "CONTRADICTED"),
                Unproven = correlated.Count(v => v.FinalStatus == "UNPROVEN")
            }
        };

        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });

        // Assert: JSON is valid, non-empty, and contains the confirmed verdict
        Assert.NotNull(json);
        Assert.Contains("CONFIRMED", json);
        Assert.Contains("Database", json);
        Assert.Contains("Summary", json);

        using var doc = JsonDocument.Parse(json);
        var summary = doc.RootElement.GetProperty("Summary");
        Assert.True(summary.GetProperty("Confirmed").GetInt32() >= 1);
    }
}
