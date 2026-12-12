using System;
using System.IO;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Layer 16: Execution Trace and Provenance Chain integration tests.
/// Verifies the cryptographic integrity of the chain, location coordinates tracking, 
/// and dynamically binding hashes to real-disk changes.
/// </summary>
public class ProvenanceChainTests : IDisposable
{
    private readonly string _tempDir;
    private readonly EngineeringCognitiveCore _cognitiveCore;

    public ProvenanceChainTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"provenance_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _cognitiveCore = new EngineeringCognitiveCore();
    }

    [Fact]
    public void AnalyzeCode_GeneratesCryptographicallyValidProvenanceChain()
    {
        string filePath = Path.Combine(_tempDir, "service.py");
        string sourceCode = @"
def initialize_system():
    load_configurations()

def load_configurations():
    pass
";
        File.WriteAllText(filePath, sourceCode);

        // Run deep cognitive core analysis
        var verdict = _cognitiveCore.AnalyzeCode("python", filePath, sourceCode);

        // Assert provenance chain exists
        Assert.NotNull(verdict.ProvenanceChain);
        var chain = verdict.ProvenanceChain;

        int declNodesCount = chain.Nodes.Count(n => n.NodeId.StartsWith("ev_decl_") && n.NodeHash != null);
        Assert.Equal(2, declNodesCount);

        // Verify the parent signatures and nodes links are intact
        bool verified = chain.VerifyIntegrity();
        Assert.True(verified, "The cryptographic provenance chain has broken hashes or invalid parent signatures.");
    }

    [Fact]
    public void FileMutation_ChangesFileHash_AndModifiesProvenanceSignature()
    {
        string filePath = Path.Combine(_tempDir, "app.py");
        
        // Version A
        string codeA = @"
def run():
    execute()
";
        File.WriteAllText(filePath, codeA);
        var verdictA = _cognitiveCore.AnalyzeCode("python", filePath, codeA);
        Assert.NotNull(verdictA.ProvenanceChain);
        string sigA = verdictA.ProvenanceChain.FinalSignature;

        // Version B (Code modified)
        string codeB = @"
def run():
    execute_fast() # Modified call
";
        File.WriteAllText(filePath, codeB);
        var verdictB = _cognitiveCore.AnalyzeCode("python", filePath, codeB);
        Assert.NotNull(verdictB.ProvenanceChain);
        string sigB = verdictB.ProvenanceChain.FinalSignature;

        // Proves that change on disk propagates to the cryptographic signature
        Assert.NotEqual(sigA, sigB);

        // Both chains must remain internally integral
        Assert.True(verdictA.ProvenanceChain.VerifyIntegrity());
        Assert.True(verdictB.ProvenanceChain.VerifyIntegrity());
    }

    [Fact]
    public void ProvenanceSpan_TracksExactAstCoordinates()
    {
        string filePath = Path.Combine(_tempDir, "logic.py");
        string sourceCode = "def process():\n    pass\n";
        File.WriteAllText(filePath, sourceCode);

        var verdict = _cognitiveCore.AnalyzeCode("python", filePath, sourceCode);
        Assert.NotNull(verdict.ProvenanceChain);

        var declNode = verdict.ProvenanceChain.Nodes.FirstOrDefault(n => n.NodeId.Contains("decl"));
        Assert.NotNull(declNode);

        // Tree-sitter coordinates are 0-indexed or 1-indexed depending on native bindings, 
        // but we verify they trace to the correct range in the file.
        Assert.Equal(1, declNode.Span.StartLine);
        Assert.Equal(0, declNode.Span.StartColumn);
        Assert.Equal(2, declNode.Span.EndLine);
        Assert.True(declNode.Span.EndColumn > 0);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
