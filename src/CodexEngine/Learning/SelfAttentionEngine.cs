using System;
using System.Collections.Generic;
using System.Linq;
using CodexEngine.Core;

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
/// Combines deterministic token projections with sinusoidal positional encoding and computes full attended output embeddings.
/// </summary>
public class SelfAttentionEngine
{
    private const uint QuerySalt = 0x5153A117U;
    private const uint KeySalt = 0x4B455953U;
    private const uint ValueSalt = 0x56414C55U;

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
        double[,] queries = GenerateEmbeddings(tokens, _dimension, QuerySalt);
        double[,] keys = GenerateEmbeddings(tokens, _dimension, KeySalt);
        double[,] values = GenerateEmbeddings(tokens, _dimension, ValueSalt);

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
            for (int j = 0; j < n; j++)
            {
                if (rawScores[i, j] > maxVal) maxVal = rawScores[i, j];
            }

            double sumExp = 0.0;
            for (int j = 0; j < n; j++)
            {
                attentionMatrix[i][j] = Math.Exp(rawScores[i, j] - maxVal);
                sumExp += attentionMatrix[i][j];
            }

            for (int j = 0; j < n; j++)
            {
                attentionMatrix[i][j] /= sumExp;
            }
        }

        // Compute attended context vectors Y = A * V and extract context norm per position
        double[] attendedNorms = new double[n];
        double totalNorm = 0.0;
        for (int i = 0; i < n; i++)
        {
            double sqNorm = 0.0;
            for (int d = 0; d < _dimension; d++)
            {
                double acc = 0.0;
                for (int j = 0; j < n; j++)
                {
                    acc += attentionMatrix[i][j] * values[j, d];
                }
                sqNorm += acc * acc;
            }
            attendedNorms[i] = Math.Sqrt(sqNorm);
            totalNorm += attendedNorms[i];
        }

        // Blend incoming attention distribution (keys targeted) with normalized attended value magnitude
        double[] rawWeights = new double[n];
        double weightSum = 0.0;
        for (int j = 0; j < n; j++)
        {
            double incomingAttention = 0.0;
            for (int i = 0; i < n; i++) incomingAttention += attentionMatrix[i][j];
            incomingAttention /= n;

            double valueMagnitude = totalNorm > 0.0 ? attendedNorms[j] / totalNorm : 1.0 / n;
            rawWeights[j] = (0.7 * incomingAttention) + (0.3 * valueMagnitude);
            weightSum += rawWeights[j];
        }

        var tokenWeights = new List<AttentionTokenWeight>(n);
        for (int j = 0; j < n; j++)
        {
            double normalized = weightSum > 0.0 ? rawWeights[j] / weightSum : 1.0 / n;
            tokenWeights.Add(new AttentionTokenWeight(tokens[j], normalized));
        }

        var highlighted = tokenWeights.OrderByDescending(w => w.Weight).ToList();
        return new AttentionResult(tokens, attentionMatrix, highlighted);
    }

    private static double[,] GenerateEmbeddings(IReadOnlyList<string> tokens, int dim, uint salt)
    {
        int n = tokens.Count;
        double[,] emb = new double[n, dim];
        for (int i = 0; i < n; i++)
        {
            string tok = tokens[i] ?? string.Empty;
            double sqNorm = 0.0;
            for (int d = 0; d < dim; d++)
            {
                // Deterministic L2-normalized semantic projection + Transformer sinusoidal positional encoding
                double semantic = (DeterministicHash.UnitInterval(tok, salt ^ (uint)d) * 2.0) - 1.0;
                double denom = Math.Pow(10000.0, (2.0 * (d / 2)) / dim);
                double posEnc = (d % 2 == 0) ? Math.Sin(i / denom) : Math.Cos(i / denom);
                double val = semantic + (0.25 * posEnc);
                emb[i, d] = val;
                sqNorm += val * val;
            }

            if (sqNorm > 0.0)
            {
                double invNorm = 1.0 / Math.Sqrt(sqNorm);
                for (int d = 0; d < dim; d++) emb[i, d] *= invNorm;
            }
        }
        return emb;
    }
}
