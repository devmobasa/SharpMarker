using System.Runtime.CompilerServices;
using SharpMarker.Domain;

namespace SharpMarker.Services.Wire;

/// <summary>
/// The encoded images this process admitted, by the array that holds each: admission hashes an image once and nothing writes to its array
/// after, so the array can be kept where it is and its id trusted, rather than copied and hashed again at each save attempt. It sits with
/// the content hashes because both image admission and storage name content by it.
/// </summary>
internal static class AdmittedImages
{
    private static readonly ConditionalWeakTable<byte[], Admitted> Arrays = new( );

    internal static void Record( byte[] bytes, AssetId id ) => Arrays.AddOrUpdate( bytes, new( id ) );

    /// <summary>Whether <paramref name="bytes"/> is an array admission hashed as <paramref name="id"/>.</summary>
    internal static bool Holds( byte[] bytes, AssetId id ) => Arrays.TryGetValue( bytes, out var admitted ) && admitted.Id == id;

    private sealed record Admitted( AssetId Id );
}
