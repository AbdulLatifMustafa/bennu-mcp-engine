using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace CodexEngine.Parser;

/// <summary>
/// Specifies the source code range coordinates for tracking information origin.
/// </summary>
public record ProvenanceSpan(
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn
)
{
    public override string ToString() => $"L{StartLine}C{StartColumn}-L{EndLine}C{EndColumn}";
}

/// <summary>
/// A single node in the cryptographic provenance chain tracking the lifecycle of an evidence block.
/// </summary>
public record ProvenanceNode(
    string NodeId,
    string FilePath,
    string FileHash,
    ProvenanceSpan Span,
    IReadOnlyList<string> EngineTrace,
    string NodeHash,          // Hash of (FilePath + FileHash + Span + EngineTrace)
    string ParentSignature    // Signature of the preceding node in the chain
);

/// <summary>
/// Cryptographically chained trace showing the sequence of logic from code-on-disk to the final decision.
/// </summary>
public class ProvenanceChain
{
    public string ChainId { get; }
    public List<ProvenanceNode> Nodes { get; } = new();
    public string RootHash { get; set; } = "GENESIS_ROOT";
    public string FinalSignature { get; set; } = "";

    public ProvenanceChain(string chainId)
    {
        ChainId = chainId ?? Guid.NewGuid().ToString("N");
    }

    public void AddNode(
        string nodeId,
        string filePath,
        string fileHash,
        ProvenanceSpan span,
        IReadOnlyList<string> engineTrace)
    {
        string parentSig = Nodes.Count > 0 ? Nodes[Nodes.Count - 1].NodeHash : RootHash;

        // Compute Node Hash = SHA256(NodeId + FilePath + FileHash + Span + EngineTrace + ParentSignature)
        string nodeHash = ComputeNodeHash(nodeId, filePath, fileHash, span, engineTrace, parentSig);

        var node = new ProvenanceNode(nodeId, filePath, fileHash, span, engineTrace, nodeHash, parentSig);
        Nodes.Add(node);

        // Update the final chain signature to be the latest node hash
        FinalSignature = nodeHash;
    }

    /// <summary>
    /// Re-evaluates all hashes in the chain to verify cryptographic integrity.
    /// Returns true if all hashes are valid and chaining is intact.
    /// </summary>
    public bool VerifyIntegrity()
    {
        if (Nodes.Count == 0) return true;

        string expectedParentSig = RootHash;
        foreach (var node in Nodes)
        {
            if (node.ParentSignature != expectedParentSig) return false;

            string computedHash = ComputeNodeHash(
                node.NodeId,
                node.FilePath,
                node.FileHash,
                node.Span,
                node.EngineTrace,
                node.ParentSignature);

            if (node.NodeHash != computedHash) return false;

            expectedParentSig = node.NodeHash;
        }

        return FinalSignature == Nodes[Nodes.Count - 1].NodeHash;
    }

    private static string ComputeNodeHash(
        string nodeId,
        string filePath,
        string fileHash,
        ProvenanceSpan span,
        IReadOnlyList<string> engineTrace,
        string parentSignature)
    {
        using var sha = SHA256.Create();
        string raw = $"{nodeId}|{filePath.Replace("\\", "/")}|{fileHash}|{span}|{string.Join(",", engineTrace)}|{parentSignature}";
        byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..16]; // 16-char short hash
    }
}
