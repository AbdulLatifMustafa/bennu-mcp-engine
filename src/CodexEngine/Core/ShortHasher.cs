using System.Security.Cryptography;
using System.Text;

namespace CodexEngine.Core;

/// <summary>
/// Utility for computing short, fixed-length cryptographic hashes.
/// Design rationale: Truncating SHA-256 to 12 hex characters strikes an optimal balance between low memory footprint and collision resistance.
/// </summary>
public static class ShortHasher
{
    /// <summary>
    /// Computes SHA-256 hash of string content and returns truncated 12-character hex representation.
    /// </summary>
    public static string ComputeShortHash(string content)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        string hex = Convert.ToHexString(hashBytes);
        return hex.Substring(0, 12).ToLowerInvariant();
    }
}
