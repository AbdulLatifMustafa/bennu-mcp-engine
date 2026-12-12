using System;

namespace CodexEngine.Core;

/// <summary>
/// Thread-safe, cross-process deterministic hashing utilities based on 64-bit and 32-bit FNV-1a
/// with SplitMix64 avalanche finalization. Replaces non-deterministic <see cref="object.GetHashCode"/>
/// and overflow-prone <c>Math.Abs(GetHashCode()) % N</c> patterns.
/// </summary>
public static class DeterministicHash
{
    private const ulong FnvOffsetBasis64 = 14695981039346656037UL;
    private const ulong FnvPrime64 = 1099511628211UL;
    private const uint FnvOffsetBasis32 = 2166136261U;
    private const uint FnvPrime32 = 16777619U;

    /// <summary>
    /// Computes a deterministic 64-bit FNV-1a hash with SplitMix64 finalization for strong bit avalanche.
    /// </summary>
    public static ulong Fnv1a64(string? value, uint salt = 0)
    {
        ulong hash = FnvOffsetBasis64;
        if (salt != 0)
        {
            hash ^= salt;
            hash *= FnvPrime64;
        }

        if (!string.IsNullOrEmpty(value))
        {
            foreach (char ch in value)
            {
                hash ^= (byte)(ch & 0xFF);
                hash *= FnvPrime64;
                byte high = (byte)(ch >> 8);
                if (high != 0)
                {
                    hash ^= high;
                    hash *= FnvPrime64;
                }
            }
        }

        // SplitMix64 finalizer so low bits have full entropy for modulo and sign extraction.
        hash ^= hash >> 30;
        hash *= 0xbf58476d1ce4e5b9UL;
        hash ^= hash >> 27;
        hash *= 0x94d049bb133111ebUL;
        hash ^= hash >> 31;
        return hash;
    }

    /// <summary>
    /// Computes a deterministic 32-bit unsigned FNV-1a hash.
    /// </summary>
    public static uint Fnv1a32(string? value, uint salt = 0)
    {
        uint hash = FnvOffsetBasis32;
        if (salt != 0)
        {
            hash ^= salt;
            hash *= FnvPrime32;
        }

        if (!string.IsNullOrEmpty(value))
        {
            foreach (char ch in value)
            {
                hash ^= (byte)(ch & 0xFF);
                hash *= FnvPrime32;
                byte high = (byte)(ch >> 8);
                if (high != 0)
                {
                    hash ^= high;
                    hash *= FnvPrime32;
                }
            }
        }

        return hash;
    }

    /// <summary>
    /// Maps <paramref name="value"/> deterministically to a non-negative bucket index in
    /// <c>[0, bucketCount - 1]</c>, avoiding <see cref="Math.Abs(int)"/> overflow on <see cref="int.MinValue"/>.
    /// </summary>
    public static int BucketIndex(string? value, int bucketCount, uint salt = 0)
    {
        if (bucketCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bucketCount), "Bucket count must be positive.");
        }

        return (int)(Fnv1a64(value, salt) % (ulong)bucketCount);
    }

    /// <summary>
    /// Returns a deterministic bipolar sign (<c>+1.0</c> or <c>-1.0</c>) for signed feature hashing and HDC bindings.
    /// </summary>
    public static double SignedUnit(string? value, uint salt = 0)
    {
        return (Fnv1a64(value, salt) & 1UL) == 0UL ? 1.0 : -1.0;
    }

    /// <summary>
    /// Maps <paramref name="value"/> deterministically to a uniform IEEE-754 double in <c>[0.0, 1.0)</c>.
    /// </summary>
    public static double UnitInterval(string? value, uint salt = 0)
    {
        return (Fnv1a64(value, salt) >> 11) * (1.0 / (1UL << 53));
    }
}
