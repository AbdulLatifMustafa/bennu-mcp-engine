using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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
    private const double PriorShrinkageWeight = 4.0;
    private const double MinPosteriorStd = 0.02;
    private const int MaxTrackedContexts = 10_000;

    private static readonly Regex RecordPattern = new(@"\brecord\s+(?:class|struct|readonly|[A-Za-z_])", RegexOptions.Compiled);
    private static readonly Regex AsyncPattern = new(@"\b(?:async|await)\b", RegexOptions.Compiled);
    private static readonly Regex BlockingAsyncPattern = new(@"(?:\.GetAwaiter\(\)\.GetResult\(\)|\.Wait\(\)|\.Result\b)", RegexOptions.Compiled);
    private static readonly Regex UnsafePattern = new(@"\bunsafe\b", RegexOptions.Compiled);
    private static readonly HashSet<string> StructuralClosers = new(StringComparer.OrdinalIgnoreCase)
    {
        "}", ")", "]", ";", "end", "pass"
    };

    private readonly DebuggingSentinel? _sentinel;
    private readonly object _statsLock = new();
    private readonly ConcurrentDictionary<string, (double Mean, double M2, int Count)> _runningStats = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (double Mean, double Std)> _priors = new(StringComparer.OrdinalIgnoreCase);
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

        int unsafeHits = UnsafePattern.Matches(codeContent).Count;
        bool hasRecord = RecordPattern.IsMatch(codeContent);
        bool hasAsync = AsyncPattern.IsMatch(codeContent);
        bool hasBlockingAsync = BlockingAsyncPattern.IsMatch(codeContent);

        var observations = new List<(string Pattern, double DevProb, bool HasEvidence)>
        {
            ("prefers_record_types",
                hasRecord ? 0.90 : GetBaselineMean("prefers_record_types", 0.85),
                hasRecord),
            ("prefers_async_await",
                hasAsync ? 0.92 : (hasBlockingAsync ? 0.15 : GetBaselineMean("prefers_async_await", 0.90)),
                hasAsync || hasBlockingAsync),
            ("unsafe_blocks",
                unsafeHits > 0 ? Math.Clamp(0.70 + 0.08 * unsafeHits, 0.70, 0.99) : 0.0,
                true)
        };

        foreach (var (pattern, devProb, hasEvidence) in observations)
        {
            double z = ComputeZScore(pattern, devProb);
            if (hasEvidence)
            {
                UpdateRunningStats(pattern, devProb);
            }
            results.Add(new AnomalyResult(pattern, devProb, z, z > 3.0));
        }

        // Verify Kneser-Ney AST prediction syntax anomalies on non-delimiter endings
        if (tokens.Length > 1)
        {
            string context = string.Join(" ", tokens.Skip(Math.Max(0, tokens.Length - 4)).Take(3));
            string actualNext = tokens[^1];
            if (!StructuralClosers.Contains(actualNext))
            {
                var prediction = PredictNextSemantic(context);
                if (prediction.Candidates.Count > 0 && !prediction.Candidates.Contains(actualNext, StringComparer.OrdinalIgnoreCase))
                {
                    double score = Math.Clamp(1.0 - prediction.Confidence, 0.0, 1.0);
                    double z = ComputeZScore("syntax_anomaly", score);
                    UpdateRunningStats("syntax_anomaly", score);
                    results.Add(new AnomalyResult("syntax_anomaly", score, z, z > 3.0));
                }
            }
        }

        return results;
    }

    private double GetBaselineMean(string pattern, double fallback)
        => _globalStats.TryGetValue(pattern, out var stats) ? stats.Mean : fallback;

    private void UpdateRunningStats(string pattern, double devProb)
    {
        lock (_statsLock)
        {
            // Online Welford update with Bayesian shrinkage toward prior (mu0, sigma0)
            var current = _runningStats.GetOrAdd(pattern, _ => (0.0, 0.0, 0));
            int newCount = current.Count + 1;
            double delta = devProb - current.Mean;
            double newMean = current.Mean + (delta / newCount);
            double delta2 = devProb - newMean;
            double newM2 = current.M2 + (delta * delta2);
            _runningStats[pattern] = (newMean, newM2, newCount);

            if (!_priors.TryGetValue(pattern, out var prior))
            {
                prior = (0.50, 0.20);
            }
            double priorVar = prior.Std * prior.Std;
            double deltaPrior = newMean - prior.Mean;

            double totalWeight = PriorShrinkageWeight + newCount;
            double postMean = ((PriorShrinkageWeight * prior.Mean) + (newCount * newMean)) / totalWeight;
            double pooledM2 = (PriorShrinkageWeight * priorVar)
                            + newM2
                            + ((PriorShrinkageWeight * newCount * deltaPrior * deltaPrior) / totalWeight);
            double postStd = Math.Max(MinPosteriorStd, Math.Sqrt(Math.Max(0.0, pooledM2 / totalWeight)));

            _globalStats[pattern] = (postMean, postStd);
        }
    }

    private void InitializeGlobalStats()
    {
        var initial = new Dictionary<string, (double Mean, double Std)>(StringComparer.OrdinalIgnoreCase)
        {
            ["prefers_record_types"] = (0.85, 0.10),
            ["prefers_async_await"] = (0.90, 0.08),
            ["type_hints"] = (0.80, 0.12),
            ["dataclass"] = (0.75, 0.15),
            ["unsafe_blocks"] = (0.05, 0.02),
            ["syntax_anomaly"] = (0.10, 0.05)
        };

        foreach (var (key, val) in initial)
        {
            _priors[key] = val;
            _globalStats[key] = val;
        }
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
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _predecessors = new(StringComparer.OrdinalIgnoreCase);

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
        if (string.IsNullOrWhiteSpace(prevToken) || string.IsNullOrWhiteSpace(nextToken) || count <= 0)
            return;

        if (_nGramCounts.Count >= MaxTrackedContexts && !_nGramCounts.ContainsKey(prevToken))
            return;

        var dict = _nGramCounts.GetOrAdd(prevToken, _ => new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase));
        dict.AddOrUpdate(nextToken, count, (_, c) => c + count);

        var preds = _predecessors.GetOrAdd(nextToken, _ => new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase));
        preds.TryAdd(prevToken, 0);
    }

    /// <summary>
    /// Predicts next semantic AST tokens using interpolated Kneser-Ney smoothing:
    /// P_KN(w_i | w_{i-1}) = max(c(w_{i-1}, w_i) - D, 0) / c(w_{i-1}) + lambda(w_{i-1}) * P_cont(w_i),
    /// where P_cont(w_i) = |{w : c(w, w_i) > 0}| / sum_{w'} |{u : c(u, w') > 0}|.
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
            int totalBigrams = Math.Max(1, nextDict.Values.Sum());
            int totalBigramTypes = Math.Max(1, _predecessors.Values.Sum(p => p.Count));
            double safeDiscount = Math.Clamp(discount, 0.0, 0.99);

            var scoredCandidates = new List<(string Token, double Prob)>(nextDict.Count);
            double lambda = (safeDiscount * nextDict.Count) / totalBigrams;

            foreach (var (nextTok, bigramCount) in nextDict)
            {
                int distinctPredecessors = _predecessors.TryGetValue(nextTok, out var preds) ? Math.Max(1, preds.Count) : 1;
                double pCont = (double)distinctPredecessors / totalBigramTypes;
                double pKN = Math.Max(bigramCount - safeDiscount, 0.0) / totalBigrams + lambda * pCont;
                scoredCandidates.Add((nextTok, Math.Clamp(pKN, 1e-6, 1.0)));
            }

            var ordered = scoredCandidates.OrderByDescending(c => c.Prob).ToList();
            var candidateTokens = ordered.Select(c => c.Token).ToList();
            double topProb = ordered[0].Prob;

            string rationale = $"Kneser-Ney AST N-gram model predicted '{candidateTokens[0]}' for context '{lastToken}' with probability P_KN = {topProb:P1}";
            return new SemanticTokenPrediction(candidateTokens, topProb, rationale);
        }

        return new SemanticTokenPrediction(new[] { "if", "return", "await" }, 0.40, $"Fallback continuation prediction for context token '{lastToken}'");
    }
}
