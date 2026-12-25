using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Hosting;

public static class SnapshotAssets
{
    /// <summary>A worker-side asset reader over a retained snapshot; copying a retained file stops with the worker's token.</summary>
    public static Func<AssetId, ReadOnlyMemory<byte>?> Reader( StoredSession? snapshot, FrozenDesktop? frozen,
        IReadOnlyDictionary<AssetId, byte[]> pending, CancellationToken stop )
    {
        var cache = new Dictionary<AssetId, ReadOnlyMemory<byte>?>( );
        foreach ( var pair in pending )
        {
            cache[pair.Key] = pair.Value;
        }

        return id =>
        {
            // Only a reader of the frozen desktop waits for a raw freeze's PNG, and only while its token allows.
            if ( frozen is not null && frozen.Id == id )
            {
                return frozen.Png( stop );
            }

            if ( !cache.TryGetValue( id, out var bytes ) )
            {
                bytes = ReadUncached( snapshot, frozen, id, stop );
                cache[id] = bytes;
            }

            return bytes;
        };
    }

    /// <summary>
    /// Another monitor's tile of a freeze of every monitor, encoded once for this reader on its worker, as a blur across a seam needs; or a
    /// retained file, copied while the token allows; or none.
    /// </summary>
    private static ReadOnlyMemory<byte>? ReadUncached( StoredSession? snapshot, FrozenDesktop? frozen, AssetId id, CancellationToken stop )
    {
        if ( frozen is not null && frozen.Tiles.TryGetValue( id, out var tile ) )
        {
            stop.ThrowIfCancellationRequested( );
            var png = CapturePixels.Png( tile );

            return png is null ? null : new ReadOnlyMemory<byte>( png );
        }

        if ( snapshot is null || !snapshot.RetainedAssets.TryGetValue( id, out var retained ) )
        {
            return null;
        }

        using var stream = new MemoryStream( );
        retained.CopyTo( stream, stop );

        return stream.ToArray( );
    }

}
