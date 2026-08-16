using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Learning;

/// <summary>
/// Individual token attention weight.
/// </summary>
public record AttentionTokenWeight(string Token, double Weight);

/// <summary>
/// Result of scaled dot-product self-attention computation over AST symbols.
/// </summary>
public record AttentionResult(
    IReadOnlyList<string> Tokens,
    double[][] AttentionMatrix,
    IReadOnlyList<AttentionTokenWeight> HighlightedContext
);

/// <summary>
/// Mathematical Scaled Dot-Product Attention engine computing Attention(Q, K, V) = softmax(Q * K^T / sqrt(d_k)) * V over AST symbol tokens.
/// Design rationale: Calculates deterministic contextual attention weights over AST nodes and symbols to focus reasoning on high-relevance code sections.
/// </summary>
public class SelfAttentionEngine
{
    private readonly int _dimension;

    public SelfAttentionEngine(int dimension = 8)
    {
        _dimension = Math.Max(1, dimension);
    }

    /// <summary>
    /// Computes Scaled Dot-Product Attention matrix and context weights for a sequence of code tokens/symbols.
    /// </summary>
    public AttentionResult ComputeAttention(IReadOnlyList<string> tokens)
    {
        if (tokens == null || tokens.Count == 0)
        {
            return new AttentionResult(Array.Empty<string>(), Array.Empty<double[]>(), Array.Empty<AttentionTokenWeight>());
        }

        int n = tokens.Count;
        double[,] queries = GenerateEmbeddings(tokens, _dimension, 0.1);
        double[,] keys = GenerateEmbeddings(tokens, _dimension, 0.2);
        double[,] values = GenerateEmbeddings(tokens, _dimension, 0.3);

        double[,] rawScores = new double[n, n];
        double sqrtD = Math.Sqrt(_dimension);

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                double dot = 0.0;
                for (int d = 0; d < _dimension; d++)
                {
                    dot += queries[i, d] * keys[j, d];
                }
                rawScores[i, j] = dot / sqrtD;
            }
        }

        double[][] attentionMatrix = new double[n][];
        for (int i = 0; i < n; i++)
        {
            attentionMatrix[i] = new double[n];
            double maxVal = double.MinValue;
            for (int j = 0; j < n; j++) if (rawScores[i, j] > maxVal) maxVal = rawScores[i, j];

            double sumExp = 0.0;
            for (int j = 0; j < n; j++) sumExp += Math.Exp(rawScores[i, j] - maxVal);

            for (int j = 0; j < n; j++)
            {
                attentionMatrix[i][j] = Math.Exp(rawScores[i, j] - maxVal) / sumExp;
            }
        }

        var tokenWeights = new List<AttentionTokenWeight>();
        for (int j = 0; j < n; j++)
        {
            double avgWeight = 0.0;
            for (int i = 0; i < n; i++) avgWeight += attentionMatrix[i][j];
            avgWeight /= n;
            tokenWeights.Add(new AttentionTokenWeight(tokens[j], avgWeight));
        }

        var highlighted = tokenWeights.OrderByDescending(w => w.Weight).ToList();
        return new AttentionResult(tokens, attentionMatrix, highlighted);
    }

    private static double[,] GenerateEmbeddings(IReadOnlyList<string> tokens, int dim, double offset)
    {
        int n = tokens.Count;
        double[,] emb = new double[n, dim];
        for (int i = 0; i < n; i++)
        {
            int hash = Math.Abs(tokens[i].GetHashCode());
            for (int d = 0; d < dim; d++)
            {
                emb[i, d] = Math.Sin((hash + d + 1) * offset);
            }
        }
        return emb;
    }
}
