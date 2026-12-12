using System;
using System.Collections.Generic;
using CodexEngine.Learning;
using Xunit;

namespace CodexEngine.Tests;

public class HyperDimensionalCompressorTests
{
    [Fact]
    public void CompressCodebaseState_ProducesValidHyperVectorAndEntropy()
    {
        var compressor = new HyperDimensionalCognitiveCompressor();
        var symbols = new List<string> { "OrderService", "ProcessOrderAsync", "Database", "Task", "CustomerDto" };
        string code = "public class OrderService { public async Task ProcessOrderAsync() { } }";

        var result = compressor.CompressCodebaseState(symbols, code);

        Assert.NotNull(result);
        Assert.NotEqual(0UL, result.HyperVectorSignature);
        Assert.True(result.SpectralGraphEntropy >= 0.0);
        Assert.True(result.PoincareDiskRadius >= 0.0 && result.PoincareDiskRadius < 1.0);
        Assert.True(result.CompressionRatioPercent > 90.0);
        Assert.StartsWith("0x", result.QuantizedBinaryHex);
        Assert.NotEmpty(result.TopologicalClusters);
    }

    [Fact]
    public void ComputeHyperHammingDistance_ReturnsCorrectDistance()
    {
        ulong v1 = 0b11110000UL;
        ulong v2 = 0b10100000UL;

        int dist = HyperDimensionalCognitiveCompressor.ComputeHyperHammingDistance(v1, v2);

        Assert.Equal(2, dist);
    }
}
