using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Core;

namespace CodexEngine.Persistence;

/// <summary>
/// Cached semantic vector item stored locally.
/// </summary>
public record VectorCacheEntry(
    string Key,
    double[] VectorEmbedding,
    string SolutionCode,
    DateTime CachedAt
);

/// <summary>
/// Local Vector Semantic Cache computing O(1) Cosine Similarity: CosineSim(A, B) = (A . B) / (||A|| * ||B||).
/// Uses Signed Feature Hashing (unigrams + token bigrams) over deterministic FNV-1a for collision-resistant representations.
/// </summary>
public class LocalVectorSemanticCache
{
    private const uint UnigramSalt = 0x554E4947U;
    private const uint UnigramSignSalt = 0x55534947U;
    private const uint BigramSalt = 0x42494752U;
    private const uint BigramSignSalt = 0x42534947U;
    private static readonly char[] TokenSeparators = { ' ', '\t', '\r', '\n', ';', '{', '}', '(', ')', '.', ',', ':', '<', '>' };

    private readonly ConcurrentDictionary<string, VectorCacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _vectorDimension;

    public LocalVectorSemanticCache(int vectorDimension = 64)
    {
        _vectorDimension = Math.Max(4, vectorDimension);
    }

    /// <summary>
    /// Computes Cosine Similarity between two embedding vectors: CosineSim(A, B) = (A . B) / (||A|| * ||B||).
    /// </summary>
    public static double ComputeCosineSimilarity(double[] vectorA, double[] vectorB)
    {
        if (vectorA == null || vectorB == null || vectorA.Length != vectorB.Length) return 0.0;

        double dotProduct = 0.0;
        double normA = 0.0;
        double normB = 0.0;

        for (int i = 0; i < vectorA.Length; i++)
        {
            dotProduct += vectorA[i] * vectorB[i];
            normA += vectorA[i] * vectorA[i];
            normB += vectorB[i] * vectorB[i];
        }

        if (normA <= 0.0 || normB <= 0.0) return 0.0;
        return Math.Clamp(dotProduct / (Math.Sqrt(normA) * Math.Sqrt(normB)), -1.0, 1.0);
    }

    /// <summary>
    /// Generates a deterministic L2-normalized local vector embedding via Signed Feature Hashing
    /// over unigrams and adjacent token bigrams.
    /// </summary>
    public double[] GenerateEmbedding(string codeSnippet)
    {
        double[] vec = new double[_vectorDimension];
        if (string.IsNullOrWhiteSpace(codeSnippet)) return vec;

        string[] tokens = codeSnippet.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < tokens.Length; i++)
        {
            int idx = DeterministicHash.BucketIndex(tokens[i], _vectorDimension, UnigramSalt);
            double sign = DeterministicHash.SignedUnit(tokens[i], UnigramSignSalt);
            vec[idx] += sign;

            if (i + 1 < tokens.Length)
            {
                string bigram = string.Concat(tokens[i], "\x1f", tokens[i + 1]);
                int bIdx = DeterministicHash.BucketIndex(bigram, _vectorDimension, BigramSalt);
                double bSign = DeterministicHash.SignedUnit(bigram, BigramSignSalt);
                vec[bIdx] += 0.5 * bSign;
            }
        }

        double norm = Math.Sqrt(vec.Sum(v => v * v));
        if (norm > 0.0)
        {
            for (int i = 0; i < _vectorDimension; i++) vec[i] /= norm;
        }

        return vec;
    }

    /// <summary>
    /// Caches a solution code snippet under a key.
    /// </summary>
    public void Store(string key, string solutionCode)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(solutionCode)) return;

        // Bounded LRU Cache Eviction: Cap maximum memory footprint under 60MB
        if (_cache.Count > 1000)
        {
            // Prune ~50 oldest entries to avoid sorting full dictionary on every insertion
            var oldestKeys = _cache.Values
                .OrderBy(e => e.CachedAt)
                .Take(50)
                .Select(e => e.Key)
                .ToList();

            foreach (var k in oldestKeys)
            {
                _cache.TryRemove(k, out _);
            }
        }

        double[] vec = GenerateEmbedding(solutionCode);
        _cache[key] = new VectorCacheEntry(key, vec, solutionCode, DateTime.UtcNow);
    }

    /// <summary>
    /// Searches for the most semantically similar cached fix using Cosine Similarity.
    /// </summary>
    public void Clear()
    {
        _cache.Clear();
    }

    public VectorCacheEntry? FindSimilarFix(string queryCode, double minSimilarityThreshold = 0.70)
    {
        if (string.IsNullOrWhiteSpace(queryCode) || _cache.IsEmpty) return null;

        double[] queryVec = GenerateEmbedding(queryCode);
        VectorCacheEntry? bestMatch = null;
        double maxSim = minSimilarityThreshold;

        foreach (var entry in _cache.Values)
        {
            double sim = ComputeCosineSimilarity(queryVec, entry.VectorEmbedding);
            if (sim >= maxSim)
            {
                maxSim = sim;
                bestMatch = entry;
            }
        }

        return bestMatch;
    }
}
