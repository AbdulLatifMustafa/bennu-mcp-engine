using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

/// <summary>
/// Result of correlating static cognitive evidence with observed runtime execution.
/// </summary>
public class CorrelatedVerdict
{
    public string FilePath { get; set; } = "";
    public string VerdictId { get; set; } = "";

    // Per-claim correlation results
    public List<CorrelatedClaimVerdict> CorrelatedClaims { get; set; } = new();

    // Aggregate cross-layer status
    public string StaticEvidenceStatus { get; set; } = "UNPROVEN";
    public string RuntimeEvidenceStatus { get; set; } = "UNPROVEN";
    public string CrossLayerCorrelationStatus { get; set; } = "NO_DATA";
    public string FinalStatus { get; set; } = "UNPROVEN";

    public int ConfirmedCount => CorrelatedClaims.Count(c => c.FinalStatus == "CONFIRMED");
    public int ContradictedCount => CorrelatedClaims.Count(c => c.FinalStatus == "CONTRADICTED");
    public int UnprovenCount => CorrelatedClaims.Count(c => c.FinalStatus == "UNPROVEN");

    public DateTime CorrelatedAt { get; set; } = DateTime.UtcNow;
}

public class CorrelatedClaimVerdict
{
    public string Claim { get; set; } = "";
    public string CalleeName { get; set; } = "";
    public string StaticStatus { get; set; } = "UNPROVEN";
    public string RuntimeStatus { get; set; } = "NO_DATA";
    public string CorrelationResult { get; set; } = "NO_DATA"; // MATCH | PARTIAL_MISMATCH | CONTRADICTION | SURPRISE_MATCH | CONSISTENT | NO_DATA
    public string FinalStatus { get; set; } = "UNPROVEN";
    public double StaticConfidence { get; set; }
    public double FinalConfidence { get; set; }
}

/// <summary>
/// Layer 14: Compares static analysis predictions (from EngineeringCognitiveCore)
/// against observed runtime execution facts (from RuntimeObservationStore).
///
/// Correlation rules:
///   PROBABLE  + Invoked+Success  → CONFIRMED        (static prediction validated)
///   PROBABLE  + Invoked+Failure  → PROBABLE          (static correct, runtime issue)
///   PROBABLE  + Never invoked    → PROBABLE          (no runtime data to contradict)
///   UNPROVEN  + Invoked+Success  → PROBABLE          (surprise: unknown call executed)
///   UNPROVEN  + Never invoked    → UNPROVEN          (consistent: nothing to contradict)
///   PROBABLE  + Wrong target     → CONTRADICTED      (static wrong, runtime different)
/// </summary>
public class RealityCorrelationEngine
{
    public CorrelatedVerdict Correlate(
        EngineeringVerdict staticVerdict,
        string filePath,
        IReadOnlyList<RuntimeObservation> observations)
    {
        if (staticVerdict == null) throw new ArgumentNullException(nameof(staticVerdict));

        var result = new CorrelatedVerdict
        {
            FilePath = filePath,
            VerdictId = staticVerdict.VerdictId,
            StaticEvidenceStatus = DeriveStaticStatus(staticVerdict)
        };

        // Build a lookup of what was actually invoked at runtime
        var invokedCallees = new HashSet<string>(
            observations
                .Where(o => o.WasInvoked)
                .Select(o => o.CalleeName),
            StringComparer.OrdinalIgnoreCase);

        var successfulCallees = new HashSet<string>(
            observations
                .Where(o => o.WasInvoked && o.ReturnedSuccess)
                .Select(o => o.CalleeName),
            StringComparer.OrdinalIgnoreCase);

        // Correlate each static claim with runtime observations
        foreach (var claim in staticVerdict.Claims)
        {
            string callee = ExtractCalleeName(claim.Claim);
            var correlated = CorrelateSingleClaim(claim, callee, invokedCallees, successfulCallees);
            result.CorrelatedClaims.Add(correlated);
        }

        // Derive aggregate runtime status
        result.RuntimeEvidenceStatus = observations.Count > 0
            ? (observations.Any(o => o.WasInvoked && o.ReturnedSuccess) ? "OBSERVED_SUCCESS" : "OBSERVED_FAILURE")
            : "NO_RUNTIME_DATA";

        // Derive cross-layer correlation status
        result.CrossLayerCorrelationStatus = DeriveCrossLayerStatus(result);

        // Derive final aggregate status
        result.FinalStatus = DeriveFinalStatus(result);

        return result;
    }

    private static CorrelatedClaimVerdict CorrelateSingleClaim(
        ClaimVerdict claim,
        string callee,
        HashSet<string> invokedCallees,
        HashSet<string> successfulCallees)
    {
        bool wasInvoked = invokedCallees.Contains(callee);
        bool wasSuccessful = successfulCallees.Contains(callee);

        string runtimeStatus = !wasInvoked ? "NOT_INVOKED"
            : wasSuccessful ? "INVOKED_SUCCESS"
            : "INVOKED_FAILURE";

        var (correlationResult, finalStatus, finalConf) = (claim.Status, runtimeStatus) switch
        {
            // Static PROBABLE + Runtime success → fully CONFIRMED
            ("PROBABLE", "INVOKED_SUCCESS") => ("MATCH", "CONFIRMED", Math.Min(1.0, claim.Confidence + 0.15)),

            // Static PROBABLE + Runtime failure → still PROBABLE (might be test failure, not wrong prediction)
            ("PROBABLE", "INVOKED_FAILURE") => ("PARTIAL_MISMATCH", "PROBABLE", claim.Confidence * 0.8),

            // Static PROBABLE + never invoked → PROBABLE (no contradiction)
            ("PROBABLE", "NOT_INVOKED") => ("NO_DATA", "PROBABLE", claim.Confidence),

            // Static UNPROVEN + actually succeeded at runtime → PROBABLE (surprise confirmation)
            ("UNPROVEN", "INVOKED_SUCCESS") => ("SURPRISE_MATCH", "PROBABLE", 0.55),

            // Static UNPROVEN + not invoked → UNPROVEN (consistent)
            ("UNPROVEN", "NOT_INVOKED") => ("CONSISTENT", "UNPROVEN", 0.0),

            // Static UNPROVEN + invoked but failed → still UNPROVEN
            ("UNPROVEN", "INVOKED_FAILURE") => ("CONSISTENT", "UNPROVEN", 0.1),

            // Anything else
            _ => ("NO_DATA", claim.Status, claim.Confidence)
        };

        return new CorrelatedClaimVerdict
        {
            Claim = claim.Claim,
            CalleeName = callee,
            StaticStatus = claim.Status,
            RuntimeStatus = runtimeStatus,
            CorrelationResult = correlationResult,
            FinalStatus = finalStatus,
            StaticConfidence = claim.Confidence,
            FinalConfidence = finalConf
        };
    }

    private static string DeriveStaticStatus(EngineeringVerdict verdict)
    {
        if (!verdict.Claims.Any()) return "NO_CLAIMS";
        if (verdict.Claims.All(c => c.Status == "PROBABLE" || c.Status == "CONFIRMED")) return "PROBABLE";
        if (verdict.Claims.Any(c => c.Status == "PROBABLE")) return "PARTIAL";
        return "UNPROVEN";
    }

    private static string DeriveCrossLayerStatus(CorrelatedVerdict result)
    {
        if (!result.CorrelatedClaims.Any()) return "NO_DATA";
        if (result.ContradictedCount > 0) return "CONTRADICTION_DETECTED";
        if (result.ConfirmedCount > 0 && result.UnprovenCount == 0) return "FULL_MATCH";
        if (result.ConfirmedCount > 0) return "PARTIAL_MATCH";
        // SURPRISE_MATCH: static was UNPROVEN but runtime confirmed execution — elevates to PARTIAL_MATCH
        if (result.CorrelatedClaims.Any(c => c.CorrelationResult == "SURPRISE_MATCH")) return "PARTIAL_MATCH";
        if (result.CorrelatedClaims.All(c => c.RuntimeStatus == "NOT_INVOKED")) return "NO_DATA";
        return "CONSISTENT";
    }

    private static string DeriveFinalStatus(CorrelatedVerdict result)
    {
        if (result.ContradictedCount > 0) return "CONTRADICTED";
        if (result.CrossLayerCorrelationStatus == "FULL_MATCH") return "CONFIRMED";
        if (result.CrossLayerCorrelationStatus == "PARTIAL_MATCH") return "PROBABLE";
        if (result.StaticEvidenceStatus == "PROBABLE") return "PROBABLE";
        return "UNPROVEN";
    }

    private static string ExtractCalleeName(string claim)
    {
        // Claim format: "Call 'X' binds to Declaration 'Y'"
        int start = claim.IndexOf("'", StringComparison.Ordinal);
        int end = claim.IndexOf("'", start + 1, StringComparison.Ordinal);
        if (start >= 0 && end > start)
            return claim.Substring(start + 1, end - start - 1);
        return claim;
    }
}
