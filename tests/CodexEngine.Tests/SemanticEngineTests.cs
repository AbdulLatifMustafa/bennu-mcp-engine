using System.IO;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Sentinel;
using CodexEngine.Watcher;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for Layers 4, 5, and 6: Codex Semantic Intelligence Layer.
/// </summary>
public class SemanticEngineTests
{
    [Fact]
    public void TestLayer4_DataFlowAndTaintTracking()
    {
        var analyzer = new DataFlowAnalyzer();
        string pyCode = @"
def process(user_input):
    cmd = user_input
    eval(cmd)
";

        var result = analyzer.TrackTaint(pyCode, "python");
        Assert.NotEmpty(result.TaintPaths);
        Assert.Contains(result.TaintPaths, p => p.SourceVariable == "user_input" && p.SinkFunction == "eval");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC004_INSECURE_EVAL");
    }

    [Fact]
    public void TestLayer4_CausalImpactAnalysis()
    {
        var analyzer = new DataFlowAnalyzer();
        var impact = analyzer.AnalyzeChangeImpact("Services/AuthService.cs", "public void UpdatePassword(string user, string hash)");

        Assert.NotEmpty(impact.AffectedVars);
        Assert.NotEmpty(impact.AffectedLines);
        Assert.NotEmpty(impact.AffectedFunctions);
        Assert.True(impact.RiskScore > 0.0 && impact.RiskScore <= 1.0);
    }

    [Fact]
    public void TestLayer5_AnomalyDetectorZScoreCalculation()
    {
        var sentinel = new DebuggingSentinel();
        var detector = new AnomalyDetector(sentinel);

        // devMean 0.10 vs global 0.85 -> Z-Score = |0.10 - 0.85| / 0.101 = 7.42 > 3.0
        double zScore = detector.ComputeZScore("prefers_record_types", 0.10);
        Assert.True(zScore > 3.0);
    }

    [Fact]
    public void TestLayer5_KneserNeySemanticTokenPrediction()
    {
        var detector = new AnomalyDetector();
        var prediction = detector.PredictNextSemantic("public class User { using");

        Assert.NotEmpty(prediction.Candidates);
        Assert.Contains(prediction.Candidates, c => c == "System" || c == "System.Linq");
        Assert.True(prediction.Confidence > 0.0);
    }

    [Fact]
    public void TestLayer6_IntelligentFixerAndAstEditDistance()
    {
        var fixer = new IntelligentFixer();
        var treeA = TreeSitterNative.Parse("csharp", "public class UserModel { public string Name { get; set; } }");
        var treeB = TreeSitterNative.Parse("csharp", "public record UserModel { public string Name { get; set; } }");

        double editDistance = fixer.ComputeAstEditDistance(treeA, treeB);
        Assert.True(editDistance >= 0.0);

        var proposal = fixer.ProposeFix("Models/UserModel.cs", "public class UserModel { public string Name { get; set; } }", "prefers_record_types");
        Assert.NotNull(proposal);
        Assert.True(proposal.BuildPassed);
        Assert.NotNull(proposal.McpContext);
    }
}
