using CodexEngine.Learning;
using CodexEngine.Parser;
using FsCheck;
using FsCheck.Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Property-Based Tests — Independent Verification Layer.
///
/// These tests verify MATHEMATICAL INVARIANTS that must hold for any possible input.
/// They are NOT written to match the existing code — they are derived from the
/// mathematical specifications of each component.
///
/// FsCheck generates hundreds of random inputs automatically to find counterexamples.
/// A test that passes 1000 random cases cannot be "written to match" the implementation.
///
/// Addresses: "اختبارات كتبها نفس المطور" weakness.
/// </summary>
public class PropertyBasedTests
{
    // ════════════════════════════════════════════════════════════════════════
    //  BetaTendency — Mathematical Invariants
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// INVARIANT: After any sequence of observations, Probability ∈ [0, 1].
    /// Violation would mean the probability estimate is outside the valid range.
    /// </summary>
    [Property(MaxTest = 1000, DisplayName = "BetaTendency.Probability always in [0,1]")]
    public Property Probability_AlwaysInUnitInterval(bool[] observations)
    {
        var t = new BetaTendency();
        foreach (var obs in observations ?? Array.Empty<bool>()) t.Observe(obs);
        return (t.Probability >= 0.0 && t.Probability <= 1.0)
            .ToProperty()
            .Label($"Probability={t.Probability} for {observations?.Length ?? 0} observations");
    }

    /// <summary>
    /// INVARIANT: Confidence = Alpha + Beta = 2 + n (where n = number of observations).
    /// This is the fundamental Beta-Binomial identity.
    /// </summary>
    [Property(MaxTest = 500, DisplayName = "BetaTendency.Confidence = 2 + ObservationCount")]
    public Property Confidence_EqualsTwoPlusObservations(bool[] observations)
    {
        var t = new BetaTendency();
        int n = observations?.Length ?? 0;
        foreach (var obs in observations ?? Array.Empty<bool>()) t.Observe(obs);
        double expected = 2.0 + n;
        bool ok = Math.Abs(t.Confidence - expected) < 1e-9;
        return ok
            .ToProperty()
            .Label($"Confidence={t.Confidence}, expected={expected}");
    }

    /// <summary>
    /// INVARIANT: More accepted observations → higher Probability (monotonicity).
    /// Adding an acceptance cannot decrease the probability.
    /// </summary>
    [Property(MaxTest = 500, DisplayName = "BetaTendency: accepting increases Probability")]
    public Property Accepting_IncreasesOrMaintainsProbability(bool[] observations)
    {
        var t = new BetaTendency();
        foreach (var obs in observations ?? Array.Empty<bool>()) t.Observe(obs);
        double before = t.Probability;
        t.Observe(true);
        double after = t.Probability;
        return (after >= before)
            .ToProperty()
            .Label($"before={before:F4}, after={after:F4}");
    }

    /// <summary>
    /// INVARIANT: More rejected observations → lower Probability (anti-monotonicity).
    /// Adding a rejection cannot increase the probability.
    /// </summary>
    [Property(MaxTest = 500, DisplayName = "BetaTendency: rejecting decreases Probability")]
    public Property Rejecting_DecreasesOrMaintainsProbability(bool[] observations)
    {
        var t = new BetaTendency();
        foreach (var obs in observations ?? Array.Empty<bool>()) t.Observe(obs);
        double before = t.Probability;
        t.Observe(false);
        double after = t.Probability;
        return (after <= before)
            .ToProperty()
            .Label($"before={before:F4}, after={after:F4}");
    }

    /// <summary>
    /// INVARIANT: With only acceptances, Probability > 0.5.
    /// With only rejections, Probability < 0.5.
    /// </summary>
    [Property(MaxTest = 200, DisplayName = "BetaTendency: all-accept → P>0.5, all-reject → P<0.5")]
    public Property Probability_DirectionalConsistency(PositiveInt n)
    {
        int count = Math.Min(n.Get, 100);

        var allAccept = new BetaTendency();
        for (int i = 0; i < count; i++) allAccept.Observe(true);

        var allReject = new BetaTendency();
        for (int i = 0; i < count; i++) allReject.Observe(false);

        return (allAccept.Probability > 0.5 && allReject.Probability < 0.5)
            .ToProperty()
            .Label($"accept={allAccept.Probability:F4}, reject={allReject.Probability:F4}, n={count}");
    }

    /// <summary>
    /// INVARIANT: IsWarm ↔ Confidence >= 20.
    /// These two must always agree.
    /// </summary>
    [Property(MaxTest = 500, DisplayName = "BetaTendency.IsWarm ↔ Confidence >= 20")]
    public Property IsWarm_ConsistentWithConfidenceThreshold(bool[] observations)
    {
        var t = new BetaTendency();
        foreach (var obs in observations ?? Array.Empty<bool>()) t.Observe(obs);
        bool warmByFlag       = t.IsWarm;
        bool warmByConfidence = t.Confidence >= 20.0;
        return (warmByFlag == warmByConfidence)
            .ToProperty()
            .Label($"IsWarm={warmByFlag}, Confidence={t.Confidence:F1}");
    }

    /// <summary>
    /// INVARIANT: FromGlobalPrior(μ, κ) → Confidence = κ exactly.
    /// The kappa parameter must equal the initial confidence.
    /// </summary>
    [Property(MaxTest = 300, DisplayName = "BetaTendency.FromGlobalPrior: Confidence = kappa")]
    public Property GlobalPrior_ConfidenceEqualsKappa(NormalFloat meanF, PositiveInt kappaI)
    {
        double mean  = Math.Clamp((double)meanF.Get, 0.05, 0.95);
        double kappa = Math.Min(kappaI.Get, 200.0);
        kappa = Math.Max(kappa, 2.0);

        var t = BetaTendency.FromGlobalPrior(mean, kappa);
        bool ok = Math.Abs(t.Confidence - kappa) < 1e-9;
        return ok
            .ToProperty()
            .Label($"Confidence={t.Confidence:F6}, kappa={kappa:F6}");
    }

    /// <summary>
    /// INVARIANT: FromGlobalPrior(μ, κ) → Probability ≈ μ initially.
    /// The starting probability must match the global mean.
    /// </summary>
    [Property(MaxTest = 300, DisplayName = "BetaTendency.FromGlobalPrior: Probability ≈ globalMean")]
    public Property GlobalPrior_ProbabilityMatchesMean(NormalFloat meanF)
    {
        double mean = Math.Clamp((double)meanF.Get, 0.05, 0.95);
        var t = BetaTendency.FromGlobalPrior(mean, kappa: 10.0);
        bool ok = Math.Abs(t.Probability - mean) < 1e-9;
        return ok
            .ToProperty()
            .Label($"Probability={t.Probability:F6}, globalMean={mean:F6}");
    }

    // ════════════════════════════════════════════════════════════════════════
    //  DecayCalculator — Mathematical Invariants
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// INVARIANT: Decayed probability always stays in [0, 1].
    /// </summary>
    [Property(MaxTest = 500, DisplayName = "DecayCalculator.EffectiveProbability always in [0,1]")]
    public Property DecayedProbability_AlwaysInUnitInterval(
        PositiveInt alphaI, PositiveInt betaI, NormalFloat elapsedDaysF)
    {
        double alpha       = Math.Clamp(alphaI.Get, 0.1, 1000.0);
        double beta        = Math.Clamp(betaI.Get,  0.1, 1000.0);
        double elapsedDays = Math.Abs((double)elapsedDaysF.Get);
        var    lastSeen    = DateTime.UtcNow.AddDays(-elapsedDays);

        double prob = DecayCalculator.EffectiveProbability(alpha, beta, lastSeen);
        bool ok = prob >= 0.0 && prob <= 1.0;
        return ok
            .ToProperty()
            .Label($"prob={prob:F6}, α={alpha:F1}, β={beta:F1}, days={elapsedDays:F1}");
    }

    /// <summary>
    /// INVARIANT: As elapsed time → ∞, decayed probability → prior mean (0.5 standard).
    /// Old observations must fade toward the prior.
    /// </summary>
    [Property(MaxTest = 200, DisplayName = "DecayCalculator: very old tendency decays toward prior")]
    public Property OldTendency_DecaysTowardPrior(PositiveInt alphaI, PositiveInt betaI)
    {
        double alpha   = Math.Clamp(alphaI.Get, 1.0, 500.0);
        double beta    = Math.Clamp(betaI.Get,  1.0, 500.0);
        // 10 years ago — effectively infinite decay
        var    ancient = DateTime.UtcNow.AddDays(-3650);

        double decayed = DecayCalculator.EffectiveProbability(alpha, beta, ancient, tauDays: 30.0);
        // Must be within 0.01 of 0.5 (the Beta(1,1) prior mean)
        bool ok = Math.Abs(decayed - 0.5) < 0.01;
        return ok
            .ToProperty()
            .Label($"decayed={decayed:F6}, α={alpha:F1}, β={beta:F1}");
    }

    /// <summary>
    /// INVARIANT: A freshly observed tendency decays less than an old one.
    /// Recent evidence must be weighted more than old evidence.
    /// </summary>
    [Property(MaxTest = 300, DisplayName = "DecayCalculator: recent evidence > old evidence weight")]
    public Property RecentEvidence_WeighedMoreThanOld(PositiveInt alphaI, PositiveInt betaI)
    {
        double alpha = Math.Clamp(alphaI.Get, 5.0, 200.0);
        double beta  = 2.0; // Strong positive bias

        double recentProb  = DecayCalculator.EffectiveProbability(alpha, beta, DateTime.UtcNow.AddDays(-1));
        double ancientProb = DecayCalculator.EffectiveProbability(alpha, beta, DateTime.UtcNow.AddDays(-365));

        // Recent probability must be closer to the actual mean (α/(α+β))
        double actualMean      = alpha / (alpha + beta);
        double recentDistance  = Math.Abs(recentProb  - actualMean);
        double ancientDistance = Math.Abs(ancientProb - actualMean);

        bool ok = recentDistance <= ancientDistance;
        return ok
            .ToProperty()
            .Label($"actual={actualMean:F4}, recent={recentProb:F4}(Δ{recentDistance:F4}), " +
                   $"ancient={ancientProb:F4}(Δ{ancientDistance:F4})");
    }

    // ════════════════════════════════════════════════════════════════════════
    //  DataFlowAnalyzer — Security Invariants
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// INVARIANT: Clean code with no known sources or sinks → zero taint paths.
    /// A safe program must never produce taint findings.
    /// </summary>
    [Property(MaxTest = 200, DisplayName = "DataFlowAnalyzer: clean code → 0 taint paths")]
    public Property CleanCode_ProducesNoTaintPaths(NonEmptyString identifierF)
    {
        // Generate clean code with no taint sources (user_input, request, etc.)
        string safeIdentifier = new string(
            identifierF.Get.Where(char.IsLetter).Take(10).ToArray());
        if (string.IsNullOrEmpty(safeIdentifier)) safeIdentifier = "safeVar";

        string cleanCode = $@"
var {safeIdentifier} = ""static_value"";
var result = {safeIdentifier}.ToUpper();
Console.WriteLine(result);
";
        var analyzer = new DataFlowAnalyzer();
        var result   = analyzer.TrackTaint(cleanCode, "csharp");

        return (result.TaintPaths.Count == 0)
            .ToProperty()
            .Label($"TaintPaths={result.TaintPaths.Count} for identifier '{safeIdentifier}'");
    }

    /// <summary>
    /// INVARIANT: Code with source AND sink but a sanitizer in between → 0 taint paths.
    /// Sanitizers must break taint propagation.
    /// </summary>
    [Fact(DisplayName = "DataFlowAnalyzer: sanitizer breaks taint chain")]
    public void Sanitizer_BreaksTaintChain()
    {
        string sanitizedCode = @"
var text = user_input;
var safe = Uri.EscapeDataString(text);
SqlCommand(safe);
";
        var analyzer = new DataFlowAnalyzer();
        var result   = analyzer.TrackTaint(sanitizedCode, "csharp");

        Assert.Empty(result.TaintPaths);
    }

    /// <summary>
    /// INVARIANT: Code with direct source→sink → at least 1 taint path detected.
    /// The analyzer must catch the obvious vulnerability.
    /// </summary>
    [Fact(DisplayName = "DataFlowAnalyzer: direct source→sink produces taint finding")]
    public void DirectSourceToSink_ProducesTaintFinding()
    {
        string vulnerableCode = @"
var input = user_input;
SqlCommand(input);
";
        var analyzer = new DataFlowAnalyzer();
        var result   = analyzer.TrackTaint(vulnerableCode, "csharp");

        Assert.True(result.TaintPaths.Count > 0,
            $"Expected taint paths but got 0. SecurityFindings={result.SecurityFindings.Count}");
    }

    // ════════════════════════════════════════════════════════════════════════
    //  CausalInferenceEngine — Do-Calculus Invariants
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// INVARIANT: P(Y | do(X)) ∈ [0, 1] always.
    /// Causal probability must be a valid probability.
    /// </summary>
    [Property(MaxTest = 200, DisplayName = "CausalInference: do-probability always in [0,1]")]
    public Property DoCalcProbability_AlwaysInUnitInterval(
        NonEmptyString causeF, NonEmptyString effectF, bool[] outcomes)
    {
        string cause  = causeF.Get.Length > 20 ? causeF.Get[..20] : causeF.Get;
        string effect = effectF.Get.Length > 20 ? effectF.Get[..20] : effectF.Get;

        var engine = new CausalInferenceEngine();
        foreach (var (i, obs) in (outcomes ?? Array.Empty<bool>()).Index())
            engine.RecordObservation(cause, effect, $"ctx_{i % 3}", obs);

        var result = engine.EvaluateCausalEffect(cause, effect);
        return (result.CausalDoProbability >= 0.0 && result.CausalDoProbability <= 1.0)
            .ToProperty()
            .Label($"do-prob={result.CausalDoProbability:F4}");
    }

    /// <summary>
    /// INVARIANT: Without any observations, IsTrueCausation = false.
    /// No data should never imply causation.
    /// </summary>
    [Property(MaxTest = 100, DisplayName = "CausalInference: no observations → not true causation")]
    public Property NoObservations_IsNotTrueCausation(NonEmptyString causeF, NonEmptyString effectF)
    {
        var engine = new CausalInferenceEngine();
        var result = engine.EvaluateCausalEffect(causeF.Get, effectF.Get);
        return (!result.IsTrueCausation)
            .ToProperty()
            .Label($"IsTrueCausation={result.IsTrueCausation} with 0 observations");
    }

    /// <summary>
    /// INVARIANT: 100% co-occurrence in a single confounder context → raw correlation = 1.0.
    /// Perfect statistical correlation must be detected accurately.
    /// </summary>
    [Fact(DisplayName = "CausalInference: perfect co-occurrence → RawCorrelation = 1.0")]
    public void PerfectCoOccurrence_RawCorrelationIsOne()
    {
        var engine = new CausalInferenceEngine();
        for (int i = 0; i < 10; i++)
            engine.RecordObservation("async_refactor", "build_success", "csharp_project", effectObserved: true);

        var result = engine.EvaluateCausalEffect("async_refactor", "build_success");
        Assert.Equal(1.0, result.RawCorrelation, precision: 9);
    }
}

// Helper extension for indexed enumeration
file static class EnumerableExtensions
{
    public static IEnumerable<(int Index, T Value)> Index<T>(this IEnumerable<T> source)
        => source.Select((v, i) => (i, v));
}
