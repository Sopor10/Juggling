using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Siteswaps.Generator.Components.SiteswapLab;

/// <summary>Produces repeatable scoring offsets for a given solver variation.</summary>
internal sealed class VariationNoise
{
    private readonly byte[] _key = new byte[sizeof(int)];
    private long _counter;

    public VariationNoise(int seed) => BinaryPrimitives.WriteInt32LittleEndian(_key, seed);

    public int Next(int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        Span<byte> input = stackalloc byte[sizeof(long)];
        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        BinaryPrimitives.WriteInt64LittleEndian(input, _counter++);
        HMACSHA256.HashData(_key, input, digest);
        return (int)(BinaryPrimitives.ReadUInt32LittleEndian(digest) % (uint)maximum);
    }
}
