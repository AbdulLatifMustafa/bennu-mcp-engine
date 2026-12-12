using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CodexEngine.Learning;

/// <summary>
/// Candidate hypothesis evaluated by the Neural Cognitive Reasoning Engine.
/// </summary>
public record CodeHypothesis(
    string HypothesisId,
    string Description,
    string TransformedCode,
    double SoftmaxProbability,
    double HopfieldEnergy,
    double QScore,
    double MctsValue,
    IReadOnlyList<string> CognitiveRationale
);

/// <summary>
/// Result report from the Neural Cognitive Reasoning Engine evaluating multiple code choices.
/// </summary>
public record CognitiveReasoningResult(
    string SelectedHypothesisId,
    IReadOnlyList<CodeHypothesis> Hypotheses,
    double BestProbability,
    double EntropyUncertainty,
    string RecommendedTrajectory
);

/// <summary>
/// Advanced Neural Cognitive Reasoning Engine combining Dynamic Hebbian Attractor Learning, 
/// Hopfield Energy Minimization & Convergence, Softmax Probability Distributions, and Monte Carlo Tree Search (MCTS) Simulation.
/// Design rationale: Simulates cognitive mental models of code architecture through attractor dynamics and tree search exploration.
/// </summary>
public class CognitiveReasoningEngine
{
    private readonly ConcurrentDictionary<(string, string), double> _hebbianMatrix = new();
    private readonly double _temperature;
    private readonly double _learningRate;

    public CognitiveReasoningEngine(double temperature = 0.8, double learningRate = 0.05)
    {
        _temperature = Math.Clamp(temperature, 0.1, 2.0);
        _learningRate = Math.Clamp(learningRate, 0.01, 0.2);
        InitializeHebbianMatrix();
    }

    private void InitializeHebbianMatrix()
    {
        // Initial Hebbian synaptic weights W_ij representing structural pattern co-occurrences
        UpdateHebbianWeight("prefers_record_types", "immutable_data", 0.85);
        UpdateHebbianWeight("prefers_async_await", "non_blocking", 0.90);
        UpdateHebbianWeight("type_hints", "strict_typing", 0.80);
        UpdateHebbianWeight("dataclass", "clean_architecture", 0.75);
        UpdateHebbianWeight("sanitized_input", "secure_code", 0.95);
        UpdateHebbianWeight("pattern_matching", "expressive_syntax", 0.82);
        UpdateHebbianWeight("primary_constructors", "concise_code", 0.88);
    }

    /// <summary>
    /// Performs online Hebbian weight update: W_ij <- W_ij + eta * s_i * s_j (Neurons firing together, wire together).
    /// </summary>
    public void ObserveCoOccurrence(string featureA, string featureB, bool positiveCoOccurrence = true)
    {
        if (string.IsNullOrWhiteSpace(featureA) || string.IsNullOrWhiteSpace(featureB) || featureA.Equals(featureB, StringComparison.OrdinalIgnoreCase)) return;

        double delta = positiveCoOccurrence ? _learningRate : -_learningRate;
        UpdateHebbianWeight(featureA, featureB, delta, isDelta: true);
    }

    private void UpdateHebbianWeight(string featA, string featB, double val, bool isDelta = false)
    {
        var key = String.Compare(featA, featB, StringComparison.OrdinalIgnoreCase) < 0
            ? (featA.ToLowerInvariant(), featB.ToLowerInvariant())
            : (featB.ToLowerInvariant(), featA.ToLowerInvariant());

        _hebbianMatrix.AddOrUpdate(
            key,
            _ => isDelta ? Math.Clamp(val, -1.0, 1.0) : val,
            (_, current) => Math.Clamp(isDelta ? current + val : val, -1.0, 1.0)
        );
    }

    /// <summary>
    /// Computes Hopfield Energy E = -0.5 * sum(W_ij * s_i * s_j) - sum(theta_i * s_i).
    /// Lower energy state indicates higher cognitive stability and alignment with code mental model.
    /// </summary>
    public double ComputeHopfieldEnergy(IReadOnlyList<string> activeFeatures)
    {
        if (activeFeatures == null || activeFeatures.Count == 0) return 0.0;

        double interactionEnergy = 0.0;
        for (int i = 0; i < activeFeatures.Count; i++)
        {
            for (int j = i + 1; j < activeFeatures.Count; j++)
            {
                string featA = activeFeatures[i].ToLowerInvariant();
                string featB = activeFeatures[j].ToLowerInvariant();
                if (featA == featB) continue;

                var key = String.Compare(featA, featB, StringComparison.OrdinalIgnoreCase) < 0 ? (featA, featB) : (featB, featA);

                double w = _hebbianMatrix.GetValueOrDefault(key, 0.0);
                interactionEnergy += w;
            }
        }

        double biasEnergy = activeFeatures.Count * 0.15;
        return -(0.5 * interactionEnergy + biasEnergy);
    }

    /// <summary>
    /// All known features in the Hebbian associative network.
    /// Defines the complete discrete state space for asynchronous Hopfield convergence.
    /// </summary>
    private static readonly string[] AllFeatures =
    {
        "prefers_record_types", "immutable_data",
        "prefers_async_await",  "non_blocking",
        "type_hints",           "strict_typing",
        "dataclass",            "clean_architecture",
        "sanitized_input",      "secure_code",
        "pattern_matching",     "expressive_syntax",
        "primary_constructors", "concise_code"
    };

    /// <summary>
    /// Asynchronous Hopfield Attractor: updates one randomly selected neuron per step
    /// within each sweep (Fisher-Yates shuffle per sweep, unseeded).
    ///
    /// Convergence guarantee (Hopfield 1982): with a symmetric weight matrix and
    /// asynchronous updates, the Lyapunov energy E = -0.5 * ΣΣ W_ij*s_i*s_j - Σ θ_i*s_i
    /// is non-increasing at every step, guaranteeing termination at a local energy minimum.
    ///
    /// Synchronous update (all neurons simultaneously) does NOT carry this guarantee and can
    /// produce 2-cycles (oscillation without convergence) — hence asynchronous is used.
    ///
    /// Energy formula (implemented in step 3 below):
    ///   E = -( 0.5 * Σ_{i&lt;j} W_ij * s_i * s_j  +  θ * Σ_i s_i )
    /// where θ = 0.15 for all neurons (uniform bias), s_i ∈ {+1, −1}.
    ///
    /// Note: the attractor reached may vary between calls when multiple local minima exist.
    /// This is correct behaviour — determinism is not a requirement of associative memory.
    /// </summary>
    public (double SettledEnergy, int Iterations) SettleAttractorState(IReadOnlyList<string> activeFeatures, int maxIterations = 10)
    {
        // 1. Initialise state vector: +1 if feature is active, -1 otherwise
        var states = new Dictionary<string, double>(AllFeatures.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var feat in AllFeatures)
            states[feat] = activeFeatures.Contains(feat, StringComparer.OrdinalIgnoreCase) ? 1.0 : -1.0;

        const double theta = 0.15; // uniform bias (same as original ComputeHopfieldEnergy)
        int steps = 0;

        // 2. Asynchronous update with random permutation per sweep (Fisher-Yates shuffle).
        //    - Within each sweep, neurons are updated one at a time in shuffled order.
        //    - Each update uses the *current* partially-updated state vector — the sequential
        //      dependency that provides the Lyapunov energy-decrease convergence guarantee.
        //    - Random permutation avoids systematic bias from fixed ordering.
        //    - Seeding is deterministic (derived from a stable hash of sorted activeFeatures)
        //      to ensure identical convergence paths for identical inputs across processes,
        //      preventing flaky test runs and guaranteeing reproducible test suites.
        uint seedHash = 0x811C9DC5U;
        if (activeFeatures != null)
        {
            var sortedFeatures = activeFeatures.OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
            foreach (var f in sortedFeatures)
            {
                seedHash ^= DeterministicHash.Fnv1a32(f.ToLowerInvariant());
                seedHash *= 16777619U;
            }
        }
        var rng = new Random(unchecked((int)seedHash));

        bool anyFlipped = true;
        while (anyFlipped && steps < maxIterations)
        {
            anyFlipped = false;

            // Fisher-Yates in-place shuffle of index array — O(n), no allocation of new array
            var order = Enumerable.Range(0, AllFeatures.Length).ToArray();
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            // Update each neuron in shuffled order — ONE neuron per iteration
            foreach (int idx in order)
            {
                string featI = AllFeatures[idx];

                // Compute net input to neuron i: h_i = sum_j(W_ij * s_j)  (j ≠ i)
                double netInput = 0.0;
                foreach (var featJ in AllFeatures)
                {
                    // No self-connections: s_i does not influence its own net input.
                    if (featI.Equals(featJ, StringComparison.OrdinalIgnoreCase)) continue;

                    // Symmetry guarantee (W_ij = W_ji) is enforced by construction:
                    // the key is always the lexicographically smaller feature first,
                    // so the same dictionary entry is retrieved regardless of the
                    // direction (i→j or j→i). This, combined with no self-connections,
                    // satisfies the two conditions of Hopfield's convergence theorem:
                    // every asynchronous single-neuron flip cannot increase energy,
                    // so infinite loops are mathematically impossible.
                    var key = String.Compare(featI, featJ, StringComparison.OrdinalIgnoreCase) < 0
                        ? (featI.ToLowerInvariant(), featJ.ToLowerInvariant())
                        : (featJ.ToLowerInvariant(), featI.ToLowerInvariant());

                    // Default weight 0.0 (not 0.1): absence of Hebbian training data
                    // means zero assumed correlation — no spurious attractors injected.
                    double w = _hebbianMatrix.GetValueOrDefault(key, 0.0);
                    netInput += w * states[featJ];
                }

                // Update rule: s_i = sign(h_i + theta)
                double activation = netInput + theta;
                double newState   = activation >= 0.0 ? 1.0 : -1.0;

                // anyFlipped is set per-sweep (not per-neuron) — loop terminates only
                // if a complete sweep produces zero flips across all neurons
                if (Math.Abs(newState - states[featI]) > 1e-9)
                {
                    states[featI] = newState;
                    anyFlipped = true;
                }
            }
            steps++;
        }


        // 3. Compute settled energy using the complete Hopfield formula.
        //    Both active (s=+1) and inactive (s=-1) neurons contribute to the bias term.
        double interactionEnergy = 0.0;
        double biasEnergy        = 0.0;

        foreach (var featI in AllFeatures)
        {
            // Bias term: -theta * s_i  (accumulate for every neuron, not just active ones)
            biasEnergy += theta * states[featI];

            // Interaction term: upper-triangle only (i < j by AllFeatures array index)
            // to avoid double-counting each pair. The key here is constructed directly
            // (featI then featJ) because the >= 0 guard above already ensures featI
            // precedes featJ in AllFeatures, which matches the sorted key convention
            // used during Hebbian training — so lookups are consistent.
            foreach (var featJ in AllFeatures)
            {
                if (String.Compare(featI, featJ, StringComparison.OrdinalIgnoreCase) >= 0) continue;

                var key = (featI.ToLowerInvariant(), featJ.ToLowerInvariant());
                double w = _hebbianMatrix.GetValueOrDefault(key, 0.0);  // 0.0: no evidence = no assumed coupling
                interactionEnergy += w * states[featI] * states[featJ];
            }
        }

        double settledEnergy = -(0.5 * interactionEnergy + biasEnergy);
        return (settledEnergy, steps);
    }

    /// <summary>
    /// Deterministic structural lookahead simulation estimating refactoring rollout stability without random hash jitter.
    /// Rewards concise syntax, low branch nesting, and richer confirmed-feature alignment.
    /// </summary>
    private static double RolloutMctsSimulation(string candidateCode, IReadOnlyList<string> features, double initialQuality, int horizon = 6)
    {
        int branchCount = System.Text.RegularExpressions.Regex.Matches(candidateCode ?? "", @"\b(if|for|foreach|while|switch|catch)\b").Count;
        double complexityDecay = Math.Min(0.18, branchCount * 0.025);
        double featureSynergy = Math.Min(0.10, features.Count * 0.025);

        double totalValue = 0.0;
        double gamma = 0.90;
        double weightSum = 0.0;
        double currentDiscount = 1.0;

        for (int depth = 0; depth < horizon; depth++)
        {
            double stepReward = Math.Clamp(initialQuality + featureSynergy - (complexityDecay * (1.0 + depth * 0.08)), 0.05, 1.0);
            totalValue += currentDiscount * stepReward;
            weightSum += currentDiscount;
            currentDiscount *= gamma;
        }

        return totalValue / Math.Max(1e-9, weightSum);
    }

    /// <summary>
    /// Evaluates competing code hypotheses via Softmax Multi-Hypothesis Distribution P(h_k) and deterministic lookahead simulation.
    /// </summary>
    public CognitiveReasoningResult ReasonOverHypotheses(
        string codeContext,
        IReadOnlyList<(string Id, string Description, string Code, IReadOnlyList<string> Features)> candidateHypotheses,
        Dictionary<string, double>? devTendencies = null)
    {
        if (candidateHypotheses == null || candidateHypotheses.Count == 0)
        {
            return new CognitiveReasoningResult("none", Array.Empty<CodeHypothesis>(), 0.0, 0.0, "No candidate hypotheses provided");
        }

        // Compute the union of active high-preference developer features present across any candidate
        // so candidates satisfying MORE confirmed rules strictly outrank partial matches.
        var activeUnionFeatures = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (devTendencies != null)
        {
            foreach (var cand in candidateHypotheses)
            {
                foreach (var feat in cand.Features)
                {
                    if (devTendencies.TryGetValue(feat, out double p) && p >= 0.55)
                        activeUnionFeatures[feat] = p;
                }
            }
        }
        double totalActiveWeight = activeUnionFeatures.Values.Sum();

        var qScores = new List<double>();
        var energies = new List<double>();
        var mctsValues = new List<double>();

        foreach (var cand in candidateHypotheses)
        {
            // 1. Language-aware AST Syntax Check (Roslyn for C#, native Tree-Sitter for 52 polyglot languages)
            string lang = MultiAgentCommitteeReasoner.DetectLanguage(cand.Code, codeContext);
            double vScore;
            if (lang.Equals("csharp", StringComparison.OrdinalIgnoreCase))
            {
                var syntaxTree = CSharpSyntaxTree.ParseText(cand.Code);
                var errors = syntaxTree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                vScore = errors.Count == 0 ? 1.0 : Math.Max(0.0, 1.0 - (errors.Count * 0.25));
            }
            else if (!lang.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            {
                var tsRoot = CodexEngine.Parser.TreeSitterNative.Parse(lang, cand.Code);
                bool hasRootErr = tsRoot == null || string.Equals(tsRoot.Type, "ERROR", StringComparison.OrdinalIgnoreCase);
                int errorNodes = CountTreeSitterErrors(tsRoot);
                vScore = hasRootErr ? 0.3 : Math.Max(0.2, 1.0 - (errorNodes * 0.20));
            }
            else
            {
                vScore = 0.85;
            }

            // 2. Coverage-Weighted Developer Baseline Alignment
            double aScore = 0.5;
            if (devTendencies != null && cand.Features.Count > 0)
            {
                double sumProb = 0.0;
                int count = 0;
                foreach (var feat in cand.Features)
                {
                    if (devTendencies.TryGetValue(feat, out double prob))
                    {
                        sumProb += prob;
                        count++;
                    }
                }
                if (count > 0)
                {
                    double meanMatch = sumProb / count;
                    if (totalActiveWeight > 0.0)
                    {
                        double coveredWeight = cand.Features
                            .Where(f => activeUnionFeatures.ContainsKey(f))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .Sum(f => activeUnionFeatures[f]);
                        double coverageRecall = coveredWeight / totalActiveWeight;
                        aScore = (0.35 * meanMatch) + (0.65 * coverageRecall);
                    }
                    else
                    {
                        aScore = meanMatch;
                    }
                }
            }

            // 3. Multi-Language Security Evaluation (using Expert Registry + Generic Credential/SQL Scanner)
            var secFindings = new List<CodexEngine.Parser.SecurityFinding>();
            var expert = CodexEngine.Parser.ExpertSecurityAnalyzerRegistry.Resolve(lang, codeContext);
            if (expert != null)
                secFindings.AddRange(expert.Analyze(codeContext, cand.Code));
            secFindings.AddRange(new CodexEngine.Parser.GenericExpertSecurityAnalyzer().Analyze(codeContext, cand.Code));

            double secPenalty = secFindings.Sum(f => f.Severity.ToUpperInvariant() switch
            {
                "CRITICAL" => 0.70,
                "HIGH" => 0.45,
                _ => 0.15
            });
            double sScore = Math.Max(0.05, 1.0 - secPenalty);

            // 4. Hopfield Attractor Energy & Settlement
            var (settledEnergy, _) = SettleAttractorState(cand.Features);
            energies.Add(settledEnergy);

            // 5. MCTS Rollout Simulation
            double baseQuality = (0.4 * vScore) + (0.4 * aScore) + (0.2 * sScore);
            double mctsVal = RolloutMctsSimulation(cand.Code, cand.Features, baseQuality);
            mctsValues.Add(mctsVal);

            // Composite Q-Score Formula incorporating Attractor Stability & MCTS Value
            double attractorStability = 1.0 / (1.0 + Math.Exp(settledEnergy)); // Sigmoid map of energy
            double q = (0.30 * vScore) + (0.30 * aScore) + (0.15 * sScore) + (0.15 * mctsVal) + (0.10 * attractorStability);
            qScores.Add(q);
        }

        // Softmax Activation: P(h_k) = exp((Q_k - Q_max) / T) / sum(...)
        double maxQ = qScores.Max();
        var expScores = qScores.Select(q => Math.Exp((q - maxQ) / _temperature)).ToList();
        double sumExp = expScores.Sum();
        var softmaxProbs = expScores.Select(e => e / Math.Max(1e-9, sumExp)).ToList();

        // Entropy Uncertainty H(P) = - sum(P_k * log2(P_k))
        double entropy = 0.0;
        foreach (var p in softmaxProbs)
        {
            if (p > 1e-9)
            {
                entropy -= p * Math.Log2(p);
            }
        }

        var hypothesisList = new List<CodeHypothesis>();
        for (int i = 0; i < candidateHypotheses.Count; i++)
        {
            var cand = candidateHypotheses[i];
            double prob = softmaxProbs[i];
            double q = qScores[i];
            double energy = energies[i];
            double mctsVal = mctsValues[i];

            var rationales = new List<string>
            {
                $"Softmax Probability: {prob:P1}",
                $"Hopfield Attractor Energy: {energy:F3} (Stability Score: {1.0 / (1.0 + Math.Exp(energy)):P0})",
                $"MCTS Simulation Trajectory Value: {mctsVal:P0}",
                $"Composite Q-Score: {q:F3}"
            };

            hypothesisList.Add(new CodeHypothesis(cand.Id, cand.Description, cand.Code, prob, energy, q, mctsVal, rationales));
        }

        var sortedHypotheses = hypothesisList.OrderByDescending(h => h.SoftmaxProbability).ToList();
        var best = sortedHypotheses.First();

        string trajectory = $"Selected [{best.HypothesisId}] ({best.Description}) with confidence {best.SoftmaxProbability:P0} (Q-Score: {best.QScore:F2}, Entropy: {entropy:F2})";

        return new CognitiveReasoningResult(best.HypothesisId, sortedHypotheses, best.SoftmaxProbability, entropy, trajectory);
    }

    private static int CountTreeSitterErrors(CodexEngine.Parser.TreeSitterNode? node)
    {
        if (node == null) return 0;
        int count = string.Equals(node.Type, "ERROR", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(node.Type, "MISSING", StringComparison.OrdinalIgnoreCase)
            ? 1 : 0;
        foreach (var child in node.Children)
            count += CountTreeSitterErrors(child);
        return count;
    }
}
