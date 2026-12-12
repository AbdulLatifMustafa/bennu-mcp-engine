using System.Collections.Generic;
using CodexEngine.Learning;
using CodexEngine.Parser;
using CodexEngine.Watcher;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for Ultimate Deep Intelligence Suite (MAML Meta-Learning, Symbolic Constraint Verification, Intent Recognition, Temporal GSP Mining, Multi-Agent Committee).
/// </summary>
public class UltimateIntelligenceSuiteTests
{
    [Fact]
    public void TestMetaLearningAdapter_AdaptsFewShot()
    {
        var adapter = new MetaLearningAdapter();
        var initialParams = new Dictionary<string, double>
        {
            ["prefers_record_types"] = 0.50,
            ["prefers_async_await"] = 0.50
        };

        var observations = new List<(string Feature, bool Observed)>
        {
            ("prefers_record_types", true),
            ("prefers_record_types", true),
            ("prefers_async_await", true)
        };

        var result = adapter.AdaptFewShot("task_fewshot_1", initialParams, observations);
        Assert.NotNull(result);
        Assert.True(result.AdaptedParameters["prefers_record_types"] > 0.50);
        Assert.True(result.AdaptedLoss <= result.InitialLoss);
    }

    [Fact]
    public void TestSymbolicConstraintVerifier_DetectsViolations()
    {
        var verifier = new SymbolicConstraintVerifier();
        string code = """
            public class User {
                public string GetName() {
                    return null;
                }
            }
            """;

        var result = verifier.VerifyConstraints("User.cs", code);
        Assert.NotNull(result);
        Assert.False(result.AllConstraintsSatisfied);
        Assert.NotEmpty(result.Violations);
        Assert.Equal("SYM001_NULL_RETURN_PATH", result.Violations[0].ConstraintRuleId);
    }

    [Fact]
    public void TestIntentRecognizer_ClassifiesSecurityIntent()
    {
        var recognizer = new IntentRecognizer();
        string diff = "+ try { string query = SqlParameter(input); } catch (Exception ex) {}";

        var result = recognizer.ClassifyIntent(diff);
        Assert.NotNull(result);
        Assert.Equal(DeveloperIntentCategory.SecurityHardening, result.PrimaryIntent);
        Assert.True(result.Confidence > 0.50);
    }

    [Fact]
    public void TestTemporalPatternMiner_MinesGspSequences()
    {
        var miner = new TemporalPatternMiner();
        miner.RecordSessionSequence(new List<string> { "EditController", "EditService" });
        miner.RecordSessionSequence(new List<string> { "EditController", "EditService" });

        var result = miner.MinePatterns(minSupport: 1);
        Assert.NotNull(result);
        Assert.NotEmpty(result.DiscoveredPatterns);
        Assert.Equal("EditService", result.DiscoveredPatterns[0].PredictedNextStep);
    }

    [Fact]
    public void TestMultiAgentCommitteeReasoner_EvaluatesProposal()
    {
        var committee = new MultiAgentCommitteeReasoner();
        string code = "public record UserModel { public async Task SaveAsync() { await Task.CompletedTask; } }";

        var result = committee.EvaluateProposal("Proposal_RecordSave", code);
        Assert.NotNull(result);
        Assert.True(result.FinalApproved);
        Assert.Equal(3, result.AgentVotes.Count);
        Assert.True(result.WeightedApprovalScore >= 0.60);
    }
}
