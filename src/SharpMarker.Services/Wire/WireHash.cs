using System.Security.Cryptography;
using System.Text.Json;

namespace SharpMarker.Services.Wire;

/// <summary>
/// How the stored and copied formats name content: the lowercase hexadecimal SHA-256 of an image's bytes, of a root file, of a shape, and of
/// a geometry's canonical JSON, which keys the geometry pools.
/// </summary>
internal static class WireHash
{
    internal static string Of( ReadOnlySpan<byte> bytes ) => Convert.ToHexStringLower( SHA256.HashData( bytes ) );

    /// <summary>A geometry's canonical JSON, whose hash is its key in a geometry pool.</summary>
    internal static byte[] GeometryBytes( GeometryDto geometry ) => JsonSerializer.SerializeToUtf8Bytes( geometry, SessionJson.Default.GeometryDto );
}
