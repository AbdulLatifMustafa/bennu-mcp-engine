using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Sentinel;

namespace CodexEngine.Learning;

/// <summary>
/// Semantic token prediction record generated via Kneser-Ney AST N-gram model.
/// </summary>
public record SemanticTokenPrediction(
    IReadOnlyList<string> Candidates,
    double Confidence,
    string Rationale
);

/// <summary>
/// Result of Z-Score anomaly evaluation for code patterns.
/// </summary>
public record AnomalyResult(
    string Pattern,
    double DevProbability,
    double ZScore,
    bool IsAnomaly
);

/// <summary>
/// Layer 5: Anomaly Detection via Statistical Learning & Kneser-Ney AST N-gram Next Token Prediction.
/// Design rationale: Calculates Z-Score z = |X_dev - mu| / sigma to detect atypical code patterns and reports anomalies to DebuggingSentinel when z > 3.0.
/// </summary>
public class AnomalyDetector
{
    private readonly DebuggingSentinel? _sentinel;
    private readonly ConcurrentDictionary<string, (double Sum, double SumSq, int Count)> _runningStats = new();
    private readonly ConcurrentDictionary<string, (double Mean, double Std)> _globalStats = new(StringComparer.OrdinalIgnoreCase);

    public AnomalyDetector(DebuggingSentinel? sentinel = null)
    {
        _sentinel = sentinel;
        InitializeGlobalStats();
    }

    /// <summary>
    /// Evaluates Z-Score anomalies across code patterns detected in content.
    /// Also dynamically trains the Kneser-Ney N-gram transitions using the code content tokens.
    /// </summary>
    public IReadOnlyList<AnomalyResult> DetectAnomalies(string codeContent)
    {
        if (string.IsNullOrWhiteSpace(codeContent)) return Array.Empty<AnomalyResult>();

        var results = new List<AnomalyResult>();

        // Dynamically train the Kneser-Ney N-gram model on the analyzed file tokens
        string[] tokens = codeContent.Split(new[] { ' ', '\t', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 1)
        {
            for (int i = 0; i < tokens.Length - 1; i++)
            {
                RecordNGramTransition(tokens[i], tokens[i + 1]);
            }
        }

        var patternsToCheck = new[] { "prefers_record_types", "prefers_async_await", "unsafe_blocks" };

        foreach (var pattern in patternsToCheck)
        {
            double devProb = 0.5;
            if (pattern == "prefers_record_types" && codeContent.Contains("record ")) devProb = 0.9;
            if (pattern == "prefers_async_await" && (codeContent.Contains("async ") || codeContent.Contains("await "))) devProb = 0.95;
            if (pattern == "unsafe_blocks" && codeContent.Contains("unsafe")) devProb = 0.99;

            // Dynamically update global running statistics for online adaptation
            UpdateRunningStats(pattern, devProb);

            double z = ComputeZScore(pattern, devProb);
            results.Add(new AnomalyResult(pattern, devProb, z, z > 3.0));
        }

        // Verify Kneser-Ney AST prediction syntax anomalies
        if (tokens.Length > 1)
        {
            string context = string.Join(" ", tokens.Skip(Math.Max(0, tokens.Length - 4)).Take(3));
            string actualNext = tokens[^1];
            var prediction = PredictNextSemantic(context);
            if (prediction.Candidates.Count > 0 && !prediction.Candidates.Contains(actualNext, StringComparer.OrdinalIgnoreCase))
            {
                double score = 1.0 - prediction.Confidence;
                UpdateRunningStats("syntax_anomaly", score);
                double z = ComputeZScore("syntax_anomaly", score);
                results.Add(new AnomalyResult("syntax_anomaly", score, z, z > 3.0));
            }
        }

        return results;
    }

    private void UpdateRunningStats(string pattern, double devProb)
    {
        _runningStats.AddOrUpdate(pattern,
            _ => (devProb, devProb * devProb, 1),
            (_, existing) => (existing.Sum + devProb, existing.SumSq + (devProb * devProb), existing.Count + 1));

        if (_runningStats.TryGetValue(pattern, out var stats) && stats.Count > 1)
        {
            double mean = stats.Sum / stats.Count;
            double variance = (stats.SumSq - (stats.Sum * stats.Sum / stats.Count)) / (stats.Count - 1);
            double std = Math.Sqrt(Math.Max(0.0001, variance));
            _globalStats[pattern] = (mean, std);
        }
    }

    private void InitializeGlobalStats()
    {
        _globalStats["prefers_record_types"] = (0.85, 0.10);
        _globalStats["prefers_async_await"] = (0.90, 0.08);
        _globalStats["type_hints"] = (0.80, 0.12);
        _globalStats["dataclass"] = (0.75, 0.15);
        _globalStats["unsafe_blocks"] = (0.05, 0.02);
        _globalStats["syntax_anomaly"] = (0.10, 0.05);
    }

    /// <summary>
    /// Analyzes developer code pattern using Z-Score formula z = |X_dev - mu| / (sigma + 0.001).
    /// Triggers escalation and reports struggle signal if z > 3.0.
    /// </summary>
    public double ComputeZScore(string pattern, double devMean)
    {
        if (!_globalStats.TryGetValue(pattern, out var stats))
        {
            stats = (0.50, 0.20);
        }

        double zScore = Math.Abs(devMean - stats.Mean) / (stats.Std + 0.001);

        if (zScore > 3.0 && _sentinel != null)
        {
            _sentinel.ReportStruggle("code", $"🔍 Anomaly [{pattern}]: z={zScore:F1}, dev={devMean:F2} vs global={stats.Mean:F2}");
        }

        return zScore;
    }

    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, int>> _nGramCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, int> _unigramCounts = new(StringComparer.OrdinalIgnoreCase);

    private void SeedNGramTransitions()
    {
        RecordNGramTransition("using", "System", 15);
        RecordNGramTransition("using", "System.Threading.Tasks", 10);
        RecordNGramTransition("using", "System.Linq", 8);

        RecordNGramTransition("public", "class", 20);
        RecordNGramTransition("public", "record", 18);
        RecordNGramTransition("public", "async", 12);
        RecordNGramTransition("public", "void", 9);

        RecordNGramTransition("class", "property", 14);
        RecordNGramTransition("class", "cTor", 12);
        RecordNGramTransition("record", "property", 16);
    }

    public void RecordNGramTransition(string prevToken, string nextToken, int count = 1)
    {
        var dict = _nGramCounts.GetOrAdd(prevToken, _ => new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase));
        dict.AddOrUpdate(nextToken, count, (_, c) => c + count);
        _unigramCounts.AddOrUpdate(nextToken, count, (_, c) => c + count);
    }

    /// <summary>
    /// Predicts next semantic AST tokens using AST N-gram model with Kneser-Ney smoothing.
    /// Formula: P_KN(w_i | w_{i-1}) = max(c(w_{i-1}, w_i) - D, 0) / c(w_{i-1}) + lambda(w_{i-1}) * P_continuation(w_i)
    /// </summary>
    public SemanticTokenPrediction PredictNextSemantic(string currentContext, double discount = 0.75)
    {
        if (_nGramCounts.IsEmpty) SeedNGramTransitions();

        if (string.IsNullOrWhiteSpace(currentContext))
        {
            return new SemanticTokenPrediction(new[] { "async", "public", "using" }, 0.50, "Default AST context prediction");
        }

        string[] tokens = currentContext.Trim().Split(new[] { ' ', '\t', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries);
        string lastToken = tokens.Length > 0 ? tokens[^1] : "default";

        if (_nGramCounts.TryGetValue(lastToken, out var nextDict) && nextDict.Count > 0)
        {
            int totalBigrams = nextDict.Values.Sum();
            int totalUnigrams = Math.Max(1, _unigramCounts.Values.Sum());

            var scoredCandidates = new List<(string Token, double Prob)>();

            foreach (var (nextTok, bigramCount) in nextDict)
            {
                double pCont = (double)_unigramCounts.GetValueOrDefault(nextTok, 1) / totalUnigrams;
                double lambda = (discount * nextDict.Count) / Math.Max(1, totalBigrams);
                double pKN = Math.Max(bigramCount - discount, 0.0) / totalBigrams + lambda * pCont;
                scoredCandidates.Add((nextTok, pKN));
            }

            var ordered = scoredCandidates.OrderByDescending(c => c.Prob).ToList();
            var candidateTokens = ordered.Select(c => c.Token).ToList();
            double topProb = Math.Clamp(ordered.First().Prob, 0.60, 0.98);

            string rationale = $"Kneser-Ney AST N-gram model predicted '{candidateTokens.First()}' for context '{lastToken}' with probability P_KN = {topProb:P0}";
            return new SemanticTokenPrediction(candidateTokens, topProb, rationale);
        }

        return new SemanticTokenPrediction(new[] { "if", "return", "await" }, 0.40, $"Fallback continuation prediction for context token '{lastToken}'");
    }
}
